using System.Data;
using System.Data.Common;
using EarnMate.Application.Contracts;
using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace EarnMate.Infrastructure.Repositories;

public class PaymentWebhookEventRepository
    : Repository<PaymentWebhookEvent>,
        IPaymentWebhookEventRepository
{
    private const int FailureReasonMaxLength = 1000;

    /// <summary>Upper clamp for <see cref="GetProcessableEventIdsAsync"/> batch size.</summary>
    public const int ProcessableEventIdsMaxBatchSize = 100;

    private readonly ILogger<PaymentWebhookEventRepository> _logger;

    public PaymentWebhookEventRepository(
        EarnMateDbContext db,
        ILogger<PaymentWebhookEventRepository> logger
    )
        : base(db)
    {
        _logger = logger;
    }

    public Task<PaymentWebhookEvent?> GetByProviderEventIdAsync(
        string provider,
        string providerEventId,
        CancellationToken cancellationToken = default
    )
    {
        return Set.FirstOrDefaultAsync(
            webhookEvent =>
                webhookEvent.Provider == provider
                && webhookEvent.ProviderEventId == providerEventId,
            cancellationToken
        );
    }

    public async Task<WebhookClaimResult?> TryClaimAsync(
        int eventId,
        int leaseMinutes,
        CancellationToken cancellationToken = default
    )
    {
        if (eventId <= 0)
        {
            return null;
        }

        if (leaseMinutes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(leaseMinutes));
        }

        // Authoritative ceiling — callers cannot raise the retry limit.
        var maxAttempts = WebhookProcessingRetryPolicy.MaxAttempts;

        const string sql = """
            UPDATE dbo.PaymentWebhookEvent
            SET
                ProcessingStatus = 3,
                ProcessingStartedAt = SYSUTCDATETIME(),
                LockedUntil = DATEADD(MINUTE, @leaseMinutes, SYSUTCDATETIME()),
                ClaimToken = NEWID(),
                ProcessingAttempts = ProcessingAttempts + 1
            OUTPUT
                inserted.Id,
                inserted.ClaimToken,
                inserted.ProcessingStartedAt,
                inserted.LockedUntil,
                inserted.ProcessingAttempts,
                inserted.EventType,
                deleted.ProcessingStatus
            WHERE Id = @eventId
            AND ProcessingAttempts < @maxAttempts
            AND
            (
                ProcessingStatus = 1
                OR
                (
                    ProcessingStatus = 5
                    AND LockedUntil IS NOT NULL
                    AND LockedUntil <= SYSUTCDATETIME()
                )
                OR
                (
                    ProcessingStatus = 3
                    AND LockedUntil IS NOT NULL
                    AND LockedUntil <= SYSUTCDATETIME()
                )
                OR
                (
                    ProcessingStatus = 3
                    AND LockedUntil IS NULL
                )
            );
            """;

        await Db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var connection = Db.Database.GetDbConnection();
            await using var command = CreateCommand(connection, sql);
            AddParameter(command, "@eventId", eventId);
            AddParameter(command, "@leaseMinutes", leaseMinutes);
            AddParameter(command, "@maxAttempts", maxAttempts);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                _logger.LogInformation(
                    "Webhook claim rejected. EventId {EventId} LeaseMinutes {LeaseMinutes} MaxAttempts {MaxAttempts}",
                    eventId,
                    leaseMinutes,
                    maxAttempts
                );
                return null;
            }

            var previousStatus = (PaymentWebhookProcessingStatus)reader.GetInt32(6);
            var result = new WebhookClaimResult
            {
                EventId = reader.GetInt32(0),
                ClaimToken = reader.GetGuid(1),
                ProcessingStartedAt = DateTime.SpecifyKind(reader.GetDateTime(2), DateTimeKind.Utc),
                LockedUntil = DateTime.SpecifyKind(reader.GetDateTime(3), DateTimeKind.Utc),
                ProcessingAttempts = reader.GetInt32(4),
                EventType = reader.GetString(5),
                WasReclaim = previousStatus == PaymentWebhookProcessingStatus.Processing,
            };

            if (await reader.ReadAsync(cancellationToken))
            {
                throw new InvalidOperationException(
                    $"Claim UPDATE returned more than one row for EventId {eventId}."
                );
            }

            DetachTrackedWebhook(eventId);

            if (result.WasReclaim)
            {
                _logger.LogWarning(
                    "Webhook event reclaimed after lease expiry or null lease. EventId {EventId} EventType {EventType} ProcessingAttempts {ProcessingAttempts} Status {Status}",
                    result.EventId,
                    result.EventType,
                    result.ProcessingAttempts,
                    PaymentWebhookProcessingStatus.Processing
                );
            }
            else
            {
                _logger.LogInformation(
                    "Webhook claim successful. EventId {EventId} EventType {EventType} ProcessingAttempts {ProcessingAttempts} Status {Status}",
                    result.EventId,
                    result.EventType,
                    result.ProcessingAttempts,
                    PaymentWebhookProcessingStatus.Processing
                );
            }

            if (result.RequiresPermanentFailureOnError)
            {
                _logger.LogWarning(
                    "Webhook claim reached maximum attempts. EventId {EventId} ProcessingAttempts {ProcessingAttempts} — failure must be permanent",
                    result.EventId,
                    result.ProcessingAttempts
                );
            }

            return result;
        }
        finally
        {
            await Db.Database.CloseConnectionAsync();
        }
    }

    public async Task<IReadOnlyList<int>> GetProcessableEventIdsAsync(
        int batchSize,
        CancellationToken cancellationToken = default
    )
    {
        // Advisory only — predicates must stay identical to TryClaimAsync WHERE clause.
        // Failed + LockedUntil IS NULL is intentionally excluded (claim SQL requires non-null elapsed lock).
        // Exhausted rows (ProcessingAttempts >= max) are excluded; do not call TryMarkExhaustedEventsAsync here.
        var size = ClampProcessableBatchSize(batchSize);
        var maxAttempts = WebhookProcessingRetryPolicy.MaxAttempts;

        const string sql = """
            SELECT TOP (@batchSize) Id
            FROM dbo.PaymentWebhookEvent
            WHERE ProcessingAttempts < @maxAttempts
            AND
            (
                ProcessingStatus = 1
                OR
                (
                    ProcessingStatus = 5
                    AND LockedUntil IS NOT NULL
                    AND LockedUntil <= SYSUTCDATETIME()
                )
                OR
                (
                    ProcessingStatus = 3
                    AND LockedUntil IS NOT NULL
                    AND LockedUntil <= SYSUTCDATETIME()
                )
                OR
                (
                    ProcessingStatus = 3
                    AND LockedUntil IS NULL
                )
            )
            ORDER BY ReceivedAt ASC, Id ASC;
            """;

        var ids = new List<int>(size);

        await Db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var connection = Db.Database.GetDbConnection();
            await using var command = CreateCommand(connection, sql);
            AddParameter(command, "@batchSize", size);
            AddParameter(command, "@maxAttempts", maxAttempts);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                ids.Add(reader.GetInt32(0));
            }
        }
        finally
        {
            await Db.Database.CloseConnectionAsync();
        }

        _logger.LogInformation(
            "Webhook candidate discovery. BatchSizeRequested {BatchSizeRequested} BatchSizeUsed {BatchSizeUsed} CandidateCount {CandidateCount} MaxAttempts {MaxAttempts}",
            batchSize,
            size,
            ids.Count,
            maxAttempts
        );

        return ids;
    }

    public async Task<WebhookLeaseUpdateResult> TryCompleteAsync(
        int eventId,
        Guid claimToken,
        CancellationToken cancellationToken = default
    )
    {
        const string sql = """
            UPDATE dbo.PaymentWebhookEvent
            SET
                ProcessingStatus = 4,
                ProcessedAt = SYSUTCDATETIME(),
                LockedUntil = NULL,
                ProcessingStartedAt = NULL,
                ClaimToken = NULL,
                FailureReason = NULL
            WHERE Id = @eventId
            AND ProcessingStatus = 3
            AND ClaimToken = @claimToken
            AND LockedUntil IS NOT NULL
            AND LockedUntil > SYSUTCDATETIME();
            """;

        var rows = await ExecuteOwnershipUpdateAsync(
            sql,
            eventId,
            claimToken,
            failureReason: null,
            delayMinutes: null,
            maxAttemptsForRetryableGate: null,
            cancellationToken
        );

        if (rows == 1)
        {
            _logger.LogInformation(
                "Webhook completion successful. EventId {EventId} Status {Status}",
                eventId,
                PaymentWebhookProcessingStatus.Processed
            );
            return WebhookLeaseUpdateResult.Success();
        }

        _logger.LogWarning(
            "Webhook completion rejected. EventId {EventId} (stale token, expired lease, or wrong status)",
            eventId
        );
        return WebhookLeaseUpdateResult.Rejected();
    }

    public async Task<WebhookLeaseUpdateResult> TryMarkRetryableFailureAsync(
        int eventId,
        Guid claimToken,
        string failureReason,
        int delayMinutes,
        CancellationToken cancellationToken = default
    )
    {
        if (delayMinutes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(delayMinutes));
        }

        // Fifth (and later) attempts cannot be recorded as retryable Failed.
        const string sql = """
            UPDATE dbo.PaymentWebhookEvent
            SET
                ProcessingStatus = 5,
                FailureReason = @failureReason,
                LockedUntil = DATEADD(MINUTE, @delayMinutes, SYSUTCDATETIME()),
                ProcessingStartedAt = NULL,
                ClaimToken = NULL,
                ProcessedAt = NULL
            WHERE Id = @eventId
            AND ProcessingStatus = 3
            AND ClaimToken = @claimToken
            AND LockedUntil IS NOT NULL
            AND LockedUntil > SYSUTCDATETIME()
            AND ProcessingAttempts < @maxAttempts;
            """;

        var rows = await ExecuteOwnershipUpdateAsync(
            sql,
            eventId,
            claimToken,
            TruncateFailureReason(failureReason),
            delayMinutes,
            WebhookProcessingRetryPolicy.MaxAttempts,
            cancellationToken
        );

        if (rows == 1)
        {
            _logger.LogInformation(
                "Webhook retry scheduled. EventId {EventId} Status {Status} DelayMinutes {DelayMinutes}",
                eventId,
                PaymentWebhookProcessingStatus.Failed,
                delayMinutes
            );
            return WebhookLeaseUpdateResult.Success();
        }

        _logger.LogWarning(
            "Webhook retryable failure rejected. EventId {EventId} (stale token, expired lease, wrong status, or maximum attempts reached)",
            eventId
        );
        return WebhookLeaseUpdateResult.Rejected();
    }

    public async Task<WebhookLeaseUpdateResult> TryMarkPermanentFailureAsync(
        int eventId,
        Guid claimToken,
        string failureReason,
        CancellationToken cancellationToken = default
    )
    {
        const string sql = """
            UPDATE dbo.PaymentWebhookEvent
            SET
                ProcessingStatus = 6,
                FailureReason = @failureReason,
                LockedUntil = NULL,
                ProcessingStartedAt = NULL,
                ClaimToken = NULL,
                ProcessedAt = NULL
            WHERE Id = @eventId
            AND ProcessingStatus = 3
            AND ClaimToken = @claimToken
            AND LockedUntil IS NOT NULL
            AND LockedUntil > SYSUTCDATETIME();
            """;

        var rows = await ExecuteOwnershipUpdateAsync(
            sql,
            eventId,
            claimToken,
            TruncateFailureReason(failureReason),
            delayMinutes: null,
            maxAttemptsForRetryableGate: null,
            cancellationToken
        );

        if (rows == 1)
        {
            _logger.LogWarning(
                "Webhook permanent failure. EventId {EventId} Status {Status}",
                eventId,
                PaymentWebhookProcessingStatus.Ignored
            );
            return WebhookLeaseUpdateResult.Success();
        }

        _logger.LogWarning(
            "Webhook permanent failure rejected. EventId {EventId} (stale token, expired lease, or wrong status)",
            eventId
        );
        return WebhookLeaseUpdateResult.Rejected();
    }

    public async Task<WebhookExhaustionRecoveryResult> TryMarkExhaustedEventsAsync(
        int? eventId = null,
        CancellationToken cancellationToken = default
    )
    {
        var maxAttempts = WebhookProcessingRetryPolicy.MaxAttempts;
        var reason = TruncateFailureReason(
            WebhookProcessingRetryPolicy.ExhaustionFailureReason
        );

        // Exhausted + not actively leased:
        // - Failed with attempts >= max → Ignored (always; no further claim is possible)
        // - Processing with attempts >= max AND (null or expired lease) → Ignored
        // Active Processing leases (LockedUntil > now) are never touched.
        const string sql = """
            UPDATE dbo.PaymentWebhookEvent
            SET
                ProcessingStatus = 6,
                FailureReason = @failureReason,
                LockedUntil = NULL,
                ProcessingStartedAt = NULL,
                ClaimToken = NULL,
                ProcessedAt = NULL
            OUTPUT
                inserted.Id,
                inserted.EventType,
                inserted.ProcessingAttempts,
                deleted.ProcessingStatus
            WHERE ProcessingAttempts >= @maxAttempts
            AND (@eventId IS NULL OR Id = @eventId)
            AND
            (
                ProcessingStatus = 5
                OR
                (
                    ProcessingStatus = 3
                    AND
                    (
                        LockedUntil IS NULL
                        OR LockedUntil <= SYSUTCDATETIME()
                    )
                )
            );
            """;

        await Db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var connection = Db.Database.GetDbConnection();
            await using var command = CreateCommand(connection, sql);
            AddParameter(command, "@maxAttempts", maxAttempts);
            AddParameter(command, "@failureReason", reason);
            AddParameter(command, "@eventId", eventId is null ? DBNull.Value : eventId.Value);

            var recovered = new List<int>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var id = reader.GetInt32(0);
                var eventType = reader.GetString(1);
                var attempts = reader.GetInt32(2);
                var previousStatus = (PaymentWebhookProcessingStatus)reader.GetInt32(3);
                recovered.Add(id);
                DetachTrackedWebhook(id);

                _logger.LogWarning(
                    "Webhook exhaustion recovery. EventId {EventId} EventType {EventType} ProcessingAttempts {ProcessingAttempts} PreviousStatus {PreviousStatus} Status {Status}",
                    id,
                    eventType,
                    attempts,
                    previousStatus,
                    PaymentWebhookProcessingStatus.Ignored
                );
            }

            return new WebhookExhaustionRecoveryResult { RecoveredEventIds = recovered };
        }
        finally
        {
            await Db.Database.CloseConnectionAsync();
        }
    }

    private async Task<int> ExecuteOwnershipUpdateAsync(
        string sql,
        int eventId,
        Guid claimToken,
        string? failureReason,
        int? delayMinutes,
        int? maxAttemptsForRetryableGate,
        CancellationToken cancellationToken
    )
    {
        await Db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var connection = Db.Database.GetDbConnection();
            await using var command = CreateCommand(connection, sql);
            AddParameter(command, "@eventId", eventId);
            AddParameter(command, "@claimToken", claimToken);
            if (failureReason is not null)
            {
                AddParameter(command, "@failureReason", failureReason);
            }

            if (delayMinutes is not null)
            {
                AddParameter(command, "@delayMinutes", delayMinutes.Value);
            }

            if (maxAttemptsForRetryableGate is not null)
            {
                AddParameter(command, "@maxAttempts", maxAttemptsForRetryableGate.Value);
            }

            var rows = await command.ExecuteNonQueryAsync(cancellationToken);
            if (rows == 1)
            {
                DetachTrackedWebhook(eventId);
            }

            return rows;
        }
        finally
        {
            await Db.Database.CloseConnectionAsync();
        }
    }

    private DbCommand CreateCommand(DbConnection connection, string sql)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandType = CommandType.Text;

        var currentTransaction = Db.Database.CurrentTransaction;
        if (currentTransaction is not null)
        {
            command.Transaction = currentTransaction.GetDbTransaction();
        }

        return command;
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private void DetachTrackedWebhook(int eventId)
    {
        var tracked = Db
            .ChangeTracker.Entries<PaymentWebhookEvent>()
            .FirstOrDefault(entry => entry.Entity.Id == eventId);
        if (tracked is not null)
        {
            tracked.State = EntityState.Detached;
        }
    }

    private static string TruncateFailureReason(string? failureReason)
    {
        var safe = string.IsNullOrWhiteSpace(failureReason)
            ? "Processing failed."
            : failureReason.Trim();
        return safe.Length <= FailureReasonMaxLength
            ? safe
            : safe[..FailureReasonMaxLength];
    }

    private static int ClampProcessableBatchSize(int batchSize)
    {
        if (batchSize < 1)
        {
            return 1;
        }

        return batchSize > ProcessableEventIdsMaxBatchSize
            ? ProcessableEventIdsMaxBatchSize
            : batchSize;
    }
}
