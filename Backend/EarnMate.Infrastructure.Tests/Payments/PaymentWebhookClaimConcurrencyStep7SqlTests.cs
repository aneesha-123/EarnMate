using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Infrastructure.Repositories;

namespace EarnMate.Infrastructure.Tests.Payments;

/// <summary>
/// Groups A/B/H — additional Step 7 SQL concurrency verification on claim/lease/discovery.
/// </summary>
[Collection(WebhookClaimSqlCollection.Name)]
public class PaymentWebhookClaimConcurrencyStep7SqlTests
{
    private readonly WebhookClaimSqlFixture _fixture;

    public PaymentWebhookClaimConcurrencyStep7SqlTests(WebhookClaimSqlFixture fixture)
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
    public async Task GroupA_ConcurrentClaim_Repeated_ExactlyOneWinnerEachTime()
    {
        RequireSql();
        const int rounds = 5;
        for (var round = 0; round < rounds; round++)
        {
            var eventId = await _fixture.InsertEventAsync(PaymentWebhookProcessingStatus.Received);
            try
            {
                await using var dbA = _fixture.CreateDbContext();
                await using var dbB = _fixture.CreateDbContext();
                var barrier = new TaskCompletionSource(
                    TaskCreationOptions.RunContinuationsAsynchronously
                );

                async Task<WebhookClaimResult?> ClaimWithBarrier(PaymentWebhookEventRepository repo)
                {
                    await barrier.Task;
                    return await repo.TryClaimAsync(
                        eventId,
                        WebhookProcessingRetryPolicy.LeaseMinutes
                    );
                }

                var taskA = ClaimWithBarrier(_fixture.CreateRepository(dbA));
                var taskB = ClaimWithBarrier(_fixture.CreateRepository(dbB));
                barrier.SetResult();
                var results = await Task.WhenAll(taskA, taskB);

                var winners = results.Where(r => r is not null).ToList();
                Assert.True(winners.Count == 1, $"Round {round}: expected exactly one claim winner.");
                Assert.Equal(winners[0]!.ClaimToken, (await _fixture.LoadAsync(eventId))!.ClaimToken);

                await using var dbLose = _fixture.CreateDbContext();
                var loserToken = results.Single(r => r is null) is null
                    ? Guid.NewGuid()
                    : Guid.NewGuid();
                // Losing call returned null — any fabricated token must not complete.
                Assert.False(
                    (
                        await _fixture
                            .CreateRepository(dbLose)
                            .TryCompleteAsync(eventId, loserToken)
                    ).Succeeded
                );
            }
            finally
            {
                await _fixture.DeleteAsync(eventId);
            }
        }
    }

    [Fact]
    public async Task GroupB_StaleToken_CannotPermanentFail_ActiveLeaseCannotReclaim()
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

            await using var dbActive = _fixture.CreateDbContext();
            Assert.Null(
                await _fixture
                    .CreateRepository(dbActive)
                    .TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes)
            );

            await _fixture.ExpireLeaseAsync(eventId);

            await using var dbB = _fixture.CreateDbContext();
            var claimB = await _fixture
                .CreateRepository(dbB)
                .TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.NotNull(claimB);
            Assert.NotEqual(claimA!.ClaimToken, claimB!.ClaimToken);

            await using var dbStale = _fixture.CreateDbContext();
            var stale = _fixture.CreateRepository(dbStale);
            Assert.False(
                (
                    await stale.TryMarkPermanentFailureAsync(
                        eventId,
                        claimA.ClaimToken,
                        "stale permanent"
                    )
                ).Succeeded
            );
            Assert.False(
                (
                    await stale.TryMarkRetryableFailureAsync(
                        eventId,
                        claimA.ClaimToken,
                        "stale retry",
                        1
                    )
                ).Succeeded
            );
            Assert.True((await stale.TryCompleteAsync(eventId, claimB.ClaimToken)).Succeeded);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task GroupH_RetryBackoff_Discoverability_AndExhaustion()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(PaymentWebhookProcessingStatus.Received);
        try
        {
            await using var db = _fixture.CreateDbContext();
            var repo = _fixture.CreateRepository(db);
            var claim = await repo.TryClaimAsync(
                eventId,
                WebhookProcessingRetryPolicy.LeaseMinutes
            );
            Assert.NotNull(claim);
            Assert.Equal(1, claim!.ProcessingAttempts);

            var delay = WebhookProcessingRetryPolicy.GetRetryDelayMinutes(claim.ProcessingAttempts);
            Assert.NotNull(delay);
            Assert.True(
                (
                    await repo.TryMarkRetryableFailureAsync(
                        eventId,
                        claim.ClaimToken,
                        "retryable",
                        delay!.Value
                    )
                ).Succeeded
            );

            // Still in backoff — not discoverable / not claimable.
            await using var dbDiscover = _fixture.CreateDbContext();
            var discover = _fixture.CreateRepository(dbDiscover);
            var ids = await discover.GetProcessableEventIdsAsync(50);
            Assert.DoesNotContain(eventId, ids);
            Assert.Null(
                await discover.TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes)
            );

            // Expire backoff gate.
            await _fixture.ExpireLeaseAsync(eventId);
            ids = await discover.GetProcessableEventIdsAsync(50);
            Assert.Contains(eventId, ids);

            // Drive to attempt 5 then exhaust.
            for (var attempt = 2; attempt <= WebhookProcessingRetryPolicy.MaxAttempts; attempt++)
            {
                var c = await discover.TryClaimAsync(
                    eventId,
                    WebhookProcessingRetryPolicy.LeaseMinutes
                );
                Assert.NotNull(c);
                if (c!.RequiresPermanentFailureOnError)
                {
                    Assert.True(
                        (
                            await discover.TryMarkPermanentFailureAsync(
                                eventId,
                                c.ClaimToken,
                                "terminal"
                            )
                        ).Succeeded
                    );
                    break;
                }

                var d = WebhookProcessingRetryPolicy.GetRetryDelayMinutes(c.ProcessingAttempts);
                Assert.NotNull(d);
                Assert.True(
                    (
                        await discover.TryMarkRetryableFailureAsync(
                            eventId,
                            c.ClaimToken,
                            "retry",
                            d!.Value
                        )
                    ).Succeeded
                );
                await _fixture.ExpireLeaseAsync(eventId);
            }

            var row = await _fixture.LoadAsync(eventId);
            Assert.Equal(PaymentWebhookProcessingStatus.Ignored, row!.ProcessingStatus);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }
}
