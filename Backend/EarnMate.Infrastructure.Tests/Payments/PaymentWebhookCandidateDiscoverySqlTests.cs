using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Infrastructure.Repositories;

namespace EarnMate.Infrastructure.Tests.Payments;

/// <summary>
/// SQL Server tests for read-only webhook candidate discovery.
/// Eligibility must match <see cref="PaymentWebhookEventRepository.TryClaimAsync"/> predicates.
/// </summary>
[Collection(WebhookClaimSqlCollection.Name)]
public class PaymentWebhookCandidateDiscoverySqlTests
{
    private readonly WebhookClaimSqlFixture _fixture;

    public PaymentWebhookCandidateDiscoverySqlTests(WebhookClaimSqlFixture fixture)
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
    public async Task Received_IsDiscoverable()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(PaymentWebhookProcessingStatus.Received);
        try
        {
            var ids = await DiscoverAsync(50);
            Assert.Contains(eventId, ids);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task Failed_WithElapsedLockedUntil_IsDiscoverable()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Failed,
            processingAttempts: 1,
            lockedUntil: DateTime.UtcNow.AddMinutes(-1)
        );
        try
        {
            await _fixture.ExpireLeaseAsync(eventId);
            var ids = await DiscoverAsync(50);
            Assert.Contains(eventId, ids);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task Processing_WithExpiredLease_IsDiscoverable()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Processing,
            processingAttempts: 1,
            lockedUntil: DateTime.UtcNow.AddMinutes(5),
            claimToken: Guid.NewGuid(),
            processingStartedAt: DateTime.UtcNow
        );
        try
        {
            await _fixture.ExpireLeaseAsync(eventId);
            var ids = await DiscoverAsync(50);
            Assert.Contains(eventId, ids);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task Processing_WithActiveLease_IsExcluded()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Processing,
            processingAttempts: 1,
            lockedUntil: DateTime.UtcNow.AddMinutes(5),
            claimToken: Guid.NewGuid(),
            processingStartedAt: DateTime.UtcNow
        );
        try
        {
            var ids = await DiscoverAsync(50);
            Assert.DoesNotContain(eventId, ids);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task Processed_IsExcluded()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(PaymentWebhookProcessingStatus.Processed);
        try
        {
            var ids = await DiscoverAsync(50);
            Assert.DoesNotContain(eventId, ids);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task Ignored_IsExcluded()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(PaymentWebhookProcessingStatus.Ignored);
        try
        {
            var ids = await DiscoverAsync(50);
            Assert.DoesNotContain(eventId, ids);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task SignatureInvalid_IsExcluded()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.SignatureInvalid
        );
        try
        {
            var ids = await DiscoverAsync(50);
            Assert.DoesNotContain(eventId, ids);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task Exhausted_IsExcluded()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Failed,
            processingAttempts: WebhookProcessingRetryPolicy.MaxAttempts,
            lockedUntil: DateTime.UtcNow.AddMinutes(-1)
        );
        try
        {
            await _fixture.ExpireLeaseAsync(eventId);
            var ids = await DiscoverAsync(50);
            Assert.DoesNotContain(eventId, ids);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task Failed_StillInBackoff_IsExcluded()
    {
        RequireSql();
        var eventId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Failed,
            processingAttempts: 2,
            lockedUntil: DateTime.UtcNow.AddMinutes(10)
        );
        try
        {
            var ids = await DiscoverAsync(50);
            Assert.DoesNotContain(eventId, ids);
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    [Fact]
    public async Task NullLockedUntil_MatchesClaimSql_Exactly()
    {
        RequireSql();
        // Claim SQL: Processing + null LockedUntil is reclaimable.
        // Claim SQL: Failed + null LockedUntil is NOT reclaimable.
        var processingNull = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Processing,
            processingAttempts: 1,
            lockedUntil: null,
            claimToken: null
        );
        var failedNull = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Failed,
            processingAttempts: 1,
            lockedUntil: null
        );
        try
        {
            var ids = await DiscoverAsync(50);
            Assert.Contains(processingNull, ids);
            Assert.DoesNotContain(failedNull, ids);

            await using var db = _fixture.CreateDbContext();
            var repo = _fixture.CreateRepository(db);
            Assert.NotNull(
                await repo.TryClaimAsync(
                    processingNull,
                    WebhookProcessingRetryPolicy.LeaseMinutes
                )
            );
            Assert.Null(
                await repo.TryClaimAsync(failedNull, WebhookProcessingRetryPolicy.LeaseMinutes)
            );
        }
        finally
        {
            await _fixture.DeleteAsync(processingNull);
            await _fixture.DeleteAsync(failedNull);
        }
    }

    [Fact]
    public async Task BatchSize_IsBounded()
    {
        RequireSql();
        var inserted = new List<int>();
        try
        {
            for (var i = 0; i < 3; i++)
            {
                inserted.Add(
                    await _fixture.InsertEventAsync(
                        PaymentWebhookProcessingStatus.Received,
                        receivedAt: DateTime.UtcNow.AddMinutes(-10 + i)
                    )
                );
            }

            var ids = await DiscoverAsync(PaymentWebhookEventRepository.ProcessableEventIdsMaxBatchSize + 50);
            Assert.True(ids.Count <= PaymentWebhookEventRepository.ProcessableEventIdsMaxBatchSize);

            var single = await DiscoverAsync(1);
            Assert.True(single.Count <= 1);
        }
        finally
        {
            foreach (var id in inserted)
            {
                await _fixture.DeleteAsync(id);
            }
        }
    }

    [Fact]
    public async Task Ordering_IsOldestReceivedFirst()
    {
        RequireSql();
        var older = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Received,
            receivedAt: DateTime.UtcNow.AddHours(-2)
        );
        var newer = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Received,
            receivedAt: DateTime.UtcNow.AddHours(-1)
        );
        try
        {
            var ids = (await DiscoverAsync(100)).ToList();
            var olderIndex = ids.IndexOf(older);
            var newerIndex = ids.IndexOf(newer);
            Assert.True(olderIndex >= 0, "older event missing from discovery");
            Assert.True(newerIndex >= 0, "newer event missing from discovery");
            Assert.True(olderIndex < newerIndex, "expected ReceivedAt ASC, Id ASC ordering");
        }
        finally
        {
            await _fixture.DeleteAsync(older);
            await _fixture.DeleteAsync(newer);
        }
    }

    [Fact]
    public async Task Cancellation_IsPropagated()
    {
        RequireSql();
        await using var db = _fixture.CreateDbContext();
        var repo = _fixture.CreateRepository(db);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            repo.GetProcessableEventIdsAsync(10, cts.Token)
        );
    }

    [Fact]
    public async Task Discovery_DoesNotMutateWebhookRecords()
    {
        RequireSql();
        var token = Guid.NewGuid();
        var lockedUntil = DateTime.UtcNow.AddMinutes(3);
        var eventId = await _fixture.InsertEventAsync(
            PaymentWebhookProcessingStatus.Processing,
            processingAttempts: 2,
            lockedUntil: lockedUntil,
            claimToken: token,
            processingStartedAt: DateTime.UtcNow
        );
        try
        {
            var before = await _fixture.LoadAsync(eventId);
            Assert.NotNull(before);

            _ = await DiscoverAsync(50);

            var after = await _fixture.LoadAsync(eventId);
            Assert.NotNull(after);
            Assert.Equal(before!.ProcessingStatus, after!.ProcessingStatus);
            Assert.Equal(before.ProcessingAttempts, after.ProcessingAttempts);
            Assert.Equal(before.ClaimToken, after.ClaimToken);
            Assert.Equal(before.FailureReason, after.FailureReason);
            Assert.Equal(before.ProcessedAt, after.ProcessedAt);
            Assert.Equal(
                before.LockedUntil?.ToUniversalTime().Ticks / TimeSpan.TicksPerSecond,
                after.LockedUntil?.ToUniversalTime().Ticks / TimeSpan.TicksPerSecond
            );
        }
        finally
        {
            await _fixture.DeleteAsync(eventId);
        }
    }

    private async Task<IReadOnlyList<int>> DiscoverAsync(int batchSize)
    {
        await using var db = _fixture.CreateDbContext();
        var repo = _fixture.CreateRepository(db);
        return await repo.GetProcessableEventIdsAsync(batchSize);
    }
}
