using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Infrastructure.Tests.Payments;

/// <summary>
/// Real SQL Server concurrency tests for webhook claim / lease ownership.
/// Requires local EarnMate DB with lease columns (or EarnMate__WebhookClaimTestConnection).
/// </summary>
[Collection(WebhookClaimSqlCollection.Name)]
public class PaymentWebhookEventClaimSqlTests
{
    private readonly WebhookClaimSqlFixture _fixture;

    public PaymentWebhookEventClaimSqlTests(WebhookClaimSqlFixture fixture)
    {
        _fixture = fixture;
    }

    private void RequireSql()
    {
        // Fail (do not pass) when SQL is unavailable so NOT RUN is visible in the report.
        Assert.True(
            _fixture.IsAvailable,
            _fixture.UnavailableReason
                ?? "NOT RUN: SQL Server integration tests unavailable."
        );
    }

    [Fact]
    public async Task ConcurrentClaim_SameReceivedEvent_ExactlyOneSucceeds()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(PaymentWebhookProcessingStatus.Received);
        try
        {
            await using var dbA = _fixture.CreateDbContext();
            await using var dbB = _fixture.CreateDbContext();
            var repoA = _fixture.CreateRepository(dbA);
            var repoB = _fixture.CreateRepository(dbB);

            var taskA = repoA.TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            var taskB = repoB.TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            var results = await Task.WhenAll(taskA, taskB);

            var winners = results.Where(result => result is not null).ToList();
            Assert.Single(winners);
            Assert.Equal(1, winners[0]!.ProcessingAttempts);

            var row = await _fixture.LoadAsync(eventId);
            Assert.Equal(PaymentWebhookProcessingStatus.Processing, row!.ProcessingStatus);
            Assert.Equal(winners[0]!.ClaimToken, row.ClaimToken);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task ExpiredLease_AllowsReclaim_OldTokenCannotCompleteOrFail()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(PaymentWebhookProcessingStatus.Received);
        try
        {
            await using var dbA = _fixture.CreateDbContext();
            var claimA = await _fixture
                .CreateRepository(dbA)
                .TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.NotNull(claimA);

            await _fixture.ExpireLeaseAsync(eventId);

            await using var dbB = _fixture.CreateDbContext();
            var claimB = await _fixture
                .CreateRepository(dbB)
                .TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.NotNull(claimB);
            Assert.True(claimB.WasReclaim);
            Assert.NotEqual(claimA.ClaimToken, claimB.ClaimToken);
            Assert.Equal(2, claimB.ProcessingAttempts);

            await using var dbStale = _fixture.CreateDbContext();
            var staleRepo = _fixture.CreateRepository(dbStale);
            var completeStale = await staleRepo.TryCompleteAsync(eventId, claimA.ClaimToken);
            Assert.False(completeStale.Succeeded);

            var failStale = await staleRepo.TryMarkRetryableFailureAsync(
                eventId,
                claimA.ClaimToken,
                "stale worker",
                delayMinutes: 1
            );
            Assert.False(failStale.Succeeded);

            var completeB = await staleRepo.TryCompleteAsync(eventId, claimB.ClaimToken);
            Assert.True(completeB.Succeeded);

            var row = await _fixture.LoadAsync(eventId);
            Assert.Equal(PaymentWebhookProcessingStatus.Processed, row!.ProcessingStatus);
            Assert.Null(row.ClaimToken);
            Assert.Null(row.LockedUntil);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task ConcurrentComplete_SameClaim_OnlyOneSucceeds()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(PaymentWebhookProcessingStatus.Received);
        try
        {
            await using var dbClaim = _fixture.CreateDbContext();
            var claim = await _fixture
                .CreateRepository(dbClaim)
                .TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.NotNull(claim);

            await using var dbA = _fixture.CreateDbContext();
            await using var dbB = _fixture.CreateDbContext();
            var taskA = _fixture
                .CreateRepository(dbA)
                .TryCompleteAsync(eventId, claim.ClaimToken);
            var taskB = _fixture
                .CreateRepository(dbB)
                .TryCompleteAsync(eventId, claim.ClaimToken);
            var results = await Task.WhenAll(taskA, taskB);

            Assert.Equal(1, results.Count(result => result.Succeeded));
            Assert.Equal(1, results.Count(result => !result.Succeeded));

            var row = await _fixture.LoadAsync(eventId);
            Assert.Equal(PaymentWebhookProcessingStatus.Processed, row!.ProcessingStatus);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task ProcessingAttempts_IncrementsOnEachSuccessfulClaim()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(PaymentWebhookProcessingStatus.Received);
        try
        {
            await using var db = _fixture.CreateDbContext();
            var repo = _fixture.CreateRepository(db);

            var first = await repo.TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.Equal(1, first!.ProcessingAttempts);

            await _fixture.ExpireLeaseAsync(eventId);
            var second = await repo.TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.Equal(2, second!.ProcessingAttempts);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task FailedEvent_BeforeRetryWindow_CannotClaim_AfterWindow_CanClaim()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Failed,
            processingAttempts: 1,
            lockedUntil: DateTime.UtcNow.AddMinutes(30)
        );
        try
        {
            await using var db = _fixture.CreateDbContext();
            var repo = _fixture.CreateRepository(db);

            var early = await repo.TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.Null(early);

            await _fixture.ExpireLeaseAsync(eventId);

            var late = await repo.TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.NotNull(late);
            Assert.Equal(2, late.ProcessingAttempts);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task Processing_WithNullLockedUntil_CanBeReclaimed()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Processing,
            processingAttempts: 1,
            lockedUntil: null,
            claimToken: Guid.NewGuid(),
            processingStartedAt: DateTime.UtcNow.AddMinutes(-10)
        );
        try
        {
            await using var db = _fixture.CreateDbContext();
            var claim = await _fixture
                .CreateRepository(db)
                .TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.NotNull(claim);
            Assert.True(claim.WasReclaim);
            Assert.Equal(2, claim.ProcessingAttempts);
            Assert.True(claim.LockedUntil > DateTime.UtcNow.AddMinutes(-1));
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task ProcessedAndIgnored_CannotBeClaimed()
    {
        RequireSql();
        var processedId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Processed,
            processingAttempts: 1
        );
        var ignoredId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Ignored,
            processingAttempts: 1
        );
        try
        {
            await using var db = _fixture.CreateDbContext();
            var repo = _fixture.CreateRepository(db);

            Assert.Null(
                await repo.TryClaimAsync(processedId, WebhookProcessingRetryPolicy.LeaseMinutes)
            );
            Assert.Null(
                await repo.TryClaimAsync(ignoredId, WebhookProcessingRetryPolicy.LeaseMinutes)
            );
        }
        finally
        {
            await _fixture.DeleteAsync(processedId);
            await _fixture.DeleteAsync(ignoredId);
        }
    }

    [Fact]
    public async Task MaxAttempts_PreventsFurtherClaims()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Received,
            processingAttempts: WebhookProcessingRetryPolicy.MaxAttempts
        );
        try
        {
            await using var db = _fixture.CreateDbContext();
            var claim = await _fixture
                .CreateRepository(db)
                .TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.Null(claim);

            var row = await _fixture.LoadAsync(eventId);
            Assert.Equal(PaymentWebhookProcessingStatus.Received, row!.ProcessingStatus);
            Assert.Equal(WebhookProcessingRetryPolicy.MaxAttempts, row.ProcessingAttempts);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task PermanentFailure_WithValidToken_SetsIgnored_AndIsNotClaimable()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(PaymentWebhookProcessingStatus.Received);
        try
        {
            await using var db = _fixture.CreateDbContext();
            var repo = _fixture.CreateRepository(db);
            var claim = await repo.TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.NotNull(claim);

            var marked = await repo.TryMarkPermanentFailureAsync(
                eventId,
                claim.ClaimToken,
                "Unsupported business event"
            );
            Assert.True(marked.Succeeded);

            var row = await _fixture.LoadAsync(eventId);
            Assert.Equal(PaymentWebhookProcessingStatus.Ignored, row!.ProcessingStatus);
            Assert.Null(row.ClaimToken);
            Assert.Null(row.LockedUntil);

            Assert.Null(
                await repo.TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes)
            );
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task MissingEvent_CompleteDoesNotReportSuccess()
    {
        RequireSql();
        await using var db = _fixture.CreateDbContext();
        var result = await _fixture
            .CreateRepository(db)
            .TryCompleteAsync(eventId: -1, claimToken: Guid.NewGuid());
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task RetryableFailure_SetsFailedAndRetryGate()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(PaymentWebhookProcessingStatus.Received);
        try
        {
            await using var db = _fixture.CreateDbContext();
            var repo = _fixture.CreateRepository(db);
            var claim = await repo.TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.NotNull(claim);

            var delay = WebhookProcessingRetryPolicy.GetRetryDelayMinutes(claim.ProcessingAttempts);
            Assert.Equal(1, delay);

            var failed = await repo.TryMarkRetryableFailureAsync(
                eventId,
                claim.ClaimToken,
                "Temporary database failure",
                delay!.Value
            );
            Assert.True(failed.Succeeded);

            var row = await _fixture.LoadAsync(eventId);
            Assert.Equal(PaymentWebhookProcessingStatus.Failed, row!.ProcessingStatus);
            Assert.Null(row.ClaimToken);
            Assert.NotNull(row.LockedUntil);
            Assert.True(row.LockedUntil > DateTime.UtcNow.AddSeconds(30));
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }
}
