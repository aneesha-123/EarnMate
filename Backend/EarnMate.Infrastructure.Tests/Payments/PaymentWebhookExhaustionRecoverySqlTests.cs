using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Infrastructure.Tests.Payments;

/// <summary>
/// SQL Server tests for attempt-exhaustion recovery (Phase 3B.2 hardening).
/// </summary>
[Collection(WebhookClaimSqlCollection.Name)]
public class PaymentWebhookExhaustionRecoverySqlTests
{
    private readonly WebhookClaimSqlFixture _fixture;

    public PaymentWebhookExhaustionRecoverySqlTests(WebhookClaimSqlFixture fixture)
    {
        _fixture = fixture;
    }

    private void RequireSql()
    {
        Assert.True(
            _fixture.IsAvailable,
            _fixture.UnavailableReason
                ?? "NOT RUN: SQL Server integration tests unavailable."
        );
    }

    [Fact]
    public async Task A_FifthAttempt_CompletesSuccessfully()
    {
        RequireSql();
        // attempts already 4 → next claim becomes 5
        var eventId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Received,
            processingAttempts: WebhookProcessingRetryPolicy.MaxAttempts - 1
        );
        try
        {
            await using var db = _fixture.CreateDbContext();
            var repo = _fixture.CreateRepository(db);
            var claim = await repo.TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.NotNull(claim);
            Assert.Equal(5, claim.ProcessingAttempts);
            Assert.True(claim.RequiresPermanentFailureOnError);

            var complete = await repo.TryCompleteAsync(eventId, claim.ClaimToken);
            Assert.True(complete.Succeeded);

            var row = await _fixture.LoadAsync(eventId);
            Assert.Equal(PaymentWebhookProcessingStatus.Processed, row!.ProcessingStatus);
            Assert.Null(row.ClaimToken);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task B_FifthAttempt_FailsPermanently_BecomesIgnored()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Received,
            processingAttempts: WebhookProcessingRetryPolicy.MaxAttempts - 1
        );
        try
        {
            await using var db = _fixture.CreateDbContext();
            var repo = _fixture.CreateRepository(db);
            var claim = await repo.TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.NotNull(claim);
            Assert.Equal(
                WebhookFailureDisposition.Permanent,
                WebhookProcessingRetryPolicy.ResolveFailureDisposition(claim.ProcessingAttempts)
            );

            var retryable = await repo.TryMarkRetryableFailureAsync(
                eventId,
                claim.ClaimToken,
                "should be rejected on fifth attempt",
                delayMinutes: 1
            );
            Assert.False(retryable.Succeeded);

            var permanent = await repo.TryMarkPermanentFailureAsync(
                eventId,
                claim.ClaimToken,
                "Fifth attempt permanent failure"
            );
            Assert.True(permanent.Succeeded);

            var row = await _fixture.LoadAsync(eventId);
            Assert.Equal(PaymentWebhookProcessingStatus.Ignored, row!.ProcessingStatus);
            Assert.Null(row.ClaimToken);
            Assert.Null(row.LockedUntil);
            Assert.Null(row.ProcessingStartedAt);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task C_FifthAttemptCrash_ExpiredLease_RecoveredToIgnored()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Received,
            processingAttempts: WebhookProcessingRetryPolicy.MaxAttempts - 1
        );
        try
        {
            await using var db = _fixture.CreateDbContext();
            var repo = _fixture.CreateRepository(db);
            var claim = await repo.TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.NotNull(claim);
            Assert.Equal(5, claim.ProcessingAttempts);

            await _fixture.ExpireLeaseAsync(eventId);

            // Cannot reclaim
            Assert.Null(
                await repo.TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes)
            );

            var recovered = await repo.TryMarkExhaustedEventsAsync(eventId);
            Assert.Equal(1, recovered.RecoveredCount);
            Assert.Contains(eventId, recovered.RecoveredEventIds);

            var row = await _fixture.LoadAsync(eventId);
            Assert.Equal(PaymentWebhookProcessingStatus.Ignored, row!.ProcessingStatus);
            Assert.Equal(
                WebhookProcessingRetryPolicy.ExhaustionFailureReason,
                row.FailureReason
            );
            Assert.Null(row.ClaimToken);
            Assert.Null(row.LockedUntil);
            Assert.Null(row.ProcessingStartedAt);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task D_ExhaustedFailedEvent_BecomesIgnored()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Failed,
            processingAttempts: WebhookProcessingRetryPolicy.MaxAttempts,
            lockedUntil: DateTime.UtcNow.AddMinutes(-1)
        );
        try
        {
            await using var db = _fixture.CreateDbContext();
            var recovered = await _fixture
                .CreateRepository(db)
                .TryMarkExhaustedEventsAsync(eventId);
            Assert.Equal(1, recovered.RecoveredCount);

            var row = await _fixture.LoadAsync(eventId);
            Assert.Equal(PaymentWebhookProcessingStatus.Ignored, row!.ProcessingStatus);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task E_ActiveFifthAttemptLease_NotPrematurelyIgnored()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Received,
            processingAttempts: WebhookProcessingRetryPolicy.MaxAttempts - 1
        );
        try
        {
            await using var db = _fixture.CreateDbContext();
            var repo = _fixture.CreateRepository(db);
            var claim = await repo.TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.NotNull(claim);

            var recovered = await repo.TryMarkExhaustedEventsAsync(eventId);
            Assert.Equal(0, recovered.RecoveredCount);

            var row = await _fixture.LoadAsync(eventId);
            Assert.Equal(PaymentWebhookProcessingStatus.Processing, row!.ProcessingStatus);
            Assert.Equal(claim.ClaimToken, row.ClaimToken);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task F_RepeatedExhaustionRecovery_IsIdempotent()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Processing,
            processingAttempts: WebhookProcessingRetryPolicy.MaxAttempts,
            lockedUntil: null,
            claimToken: Guid.NewGuid(),
            processingStartedAt: DateTime.UtcNow.AddMinutes(-20)
        );
        try
        {
            await using var db = _fixture.CreateDbContext();
            var repo = _fixture.CreateRepository(db);

            var first = await repo.TryMarkExhaustedEventsAsync(eventId);
            Assert.Equal(1, first.RecoveredCount);

            var second = await repo.TryMarkExhaustedEventsAsync(eventId);
            Assert.Equal(0, second.RecoveredCount);

            var row = await _fixture.LoadAsync(eventId);
            Assert.Equal(PaymentWebhookProcessingStatus.Ignored, row!.ProcessingStatus);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task G_H_StaleWorker_RejectedAfterRecovery()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Received,
            processingAttempts: WebhookProcessingRetryPolicy.MaxAttempts - 1
        );
        try
        {
            await using var db = _fixture.CreateDbContext();
            var repo = _fixture.CreateRepository(db);
            var claim = await repo.TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.NotNull(claim);

            await _fixture.ExpireLeaseAsync(eventId);
            var recovered = await repo.TryMarkExhaustedEventsAsync(eventId);
            Assert.Equal(1, recovered.RecoveredCount);

            Assert.False((await repo.TryCompleteAsync(eventId, claim.ClaimToken)).Succeeded);
            Assert.False(
                (
                    await repo.TryMarkRetryableFailureAsync(
                        eventId,
                        claim.ClaimToken,
                        "stale",
                        delayMinutes: 1
                    )
                ).Succeeded
            );
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task I_FewerThanFiveAttempts_RemainsEligibleForRetry()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(PaymentWebhookProcessingStatus.Received);
        try
        {
            await using var db = _fixture.CreateDbContext();
            var repo = _fixture.CreateRepository(db);
            var claim = await repo.TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.NotNull(claim);
            Assert.Equal(1, claim.ProcessingAttempts);
            Assert.False(claim.RequiresPermanentFailureOnError);

            var delay = WebhookProcessingRetryPolicy.GetRetryDelayMinutes(claim.ProcessingAttempts);
            Assert.Equal(1, delay);

            var failed = await repo.TryMarkRetryableFailureAsync(
                eventId,
                claim.ClaimToken,
                "transient",
                delay!.Value
            );
            Assert.True(failed.Succeeded);

            await _fixture.ExpireLeaseAsync(eventId);
            var reclaim = await repo.TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.NotNull(reclaim);
            Assert.Equal(2, reclaim.ProcessingAttempts);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task J_Recovery_DoesNotModifyUnrelatedEvents()
    {
        RequireSql();
        var exhaustedId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Failed,
            processingAttempts: WebhookProcessingRetryPolicy.MaxAttempts,
            lockedUntil: DateTime.UtcNow.AddMinutes(-1)
        );
        var healthyId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Received,
            processingAttempts: 0
        );
        var activeLeaseId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Received,
            processingAttempts: WebhookProcessingRetryPolicy.MaxAttempts - 1
        );
        try
        {
            await using var db = _fixture.CreateDbContext();
            var repo = _fixture.CreateRepository(db);
            var activeClaim = await repo.TryClaimAsync(
                activeLeaseId,
                WebhookProcessingRetryPolicy.LeaseMinutes
            );
            Assert.NotNull(activeClaim);

            var recovered = await repo.TryMarkExhaustedEventsAsync(exhaustedId);
            Assert.Single(recovered.RecoveredEventIds);
            Assert.Equal(exhaustedId, recovered.RecoveredEventIds[0]);

            var healthy = await _fixture.LoadAsync(healthyId);
            Assert.Equal(PaymentWebhookProcessingStatus.Received, healthy!.ProcessingStatus);

            var active = await _fixture.LoadAsync(activeLeaseId);
            Assert.Equal(PaymentWebhookProcessingStatus.Processing, active!.ProcessingStatus);
            Assert.Equal(activeClaim.ClaimToken, active.ClaimToken);
        }
        finally
        {
            await _fixture.DeleteAsync(exhaustedId);
            await _fixture.DeleteAsync(healthyId);
            await _fixture.DeleteAsync(activeLeaseId);
        }
    }
}
