using EarnMate.Domain.Entities.Payment;
using EarnMate.Infrastructure.Persistence;
using EarnMate.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace EarnMate.Infrastructure.Tests.Payments;

/// <summary>
/// Creates isolated PaymentWebhookEvent rows for SQL concurrency tests and cleans them up.
/// </summary>
public sealed class WebhookClaimSqlFixture : IAsyncLifetime
{
    public const string TestProvider = "ClaimTest";

    public string? UnavailableReason { get; private set; }

    public bool IsAvailable { get; private set; }

    public string ConnectionString => SqlServerTestConnection.ConnectionString;

    public Task InitializeAsync()
    {
        IsAvailable = SqlServerTestConnection.TryConnect(out var reason);
        UnavailableReason = reason;
        return Task.CompletedTask;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void EnsureAvailable()
    {
        if (!IsAvailable)
        {
            // Distinct from a silent skip: fails the run with an explicit NOT RUN reason
            // when the suite was expected to execute against local SQL Server.
            throw new InvalidOperationException(
                UnavailableReason ?? "NOT RUN: SQL Server integration tests unavailable."
            );
        }
    }

    public EarnMateDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<EarnMateDbContext>()
            .UseSqlServer(ConnectionString)
            .Options;
        return new EarnMateDbContext(options);
    }

    public PaymentWebhookEventRepository CreateRepository(EarnMateDbContext db) =>
        new(db, NullLogger<PaymentWebhookEventRepository>.Instance);

    public async Task<int> InsertEventAsync(
        PaymentWebhookProcessingStatus status,
        int processingAttempts = 0,
        DateTime? lockedUntil = null,
        Guid? claimToken = null,
        DateTime? processingStartedAt = null,
        string eventType = "payment.captured",
        DateTime? receivedAt = null,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = CreateDbContext();
        var row = new PaymentWebhookEvent
        {
            Provider = TestProvider,
            ProviderEventId = $"evt_{Guid.NewGuid():N}",
            EventType = eventType,
            ProcessingStatus = status,
            SignatureVerified = true,
            PayloadMinimized = "{\"event\":\"payment.captured\"}",
            ReceivedAt = receivedAt ?? DateTime.UtcNow,
            ProcessingAttempts = processingAttempts,
            LockedUntil = lockedUntil,
            ClaimToken = claimToken,
            ProcessingStartedAt = processingStartedAt,
        };
        db.PaymentWebhookEvents.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return row.Id;
    }

    public async Task ExpireLeaseAsync(int eventId, CancellationToken cancellationToken = default)
    {
        await using var db = CreateDbContext();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE dbo.PaymentWebhookEvent
            SET LockedUntil = DATEADD(SECOND, -5, SYSUTCDATETIME())
            WHERE Id = {eventId}
            """,
            cancellationToken
        );
    }

    public async Task<PaymentWebhookEvent?> LoadAsync(
        int eventId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = CreateDbContext();
        return await db.PaymentWebhookEvents.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == eventId, cancellationToken);
    }

    public async Task DeleteAsync(int eventId, CancellationToken cancellationToken = default)
    {
        await using var db = CreateDbContext();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM dbo.PaymentWebhookEvent WHERE Id = {eventId}",
            cancellationToken
        );
    }
}

[CollectionDefinition(Name)]
public sealed class WebhookClaimSqlCollection : ICollectionFixture<WebhookClaimSqlFixture>
{
    public const string Name = "WebhookClaimSql";
}
