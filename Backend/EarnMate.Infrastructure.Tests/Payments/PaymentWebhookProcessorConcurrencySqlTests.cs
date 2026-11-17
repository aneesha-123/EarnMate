using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;
using System.Text.Json;

namespace EarnMate.Infrastructure.Tests.Payments;

/// <summary>
/// Groups E/F/G — processor + SQL lease/confirmation concurrency.
/// </summary>
[Collection(PaymentConcurrencySqlCollection.Name)]
public class PaymentWebhookProcessorConcurrencySqlTests
{
    private readonly PaymentConcurrencySqlFixture _fixture;

    public PaymentWebhookProcessorConcurrencySqlTests(PaymentConcurrencySqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task GroupE_DuplicateCapturedWebhooks_FundOnce()
    {
        _fixture.EnsureAvailable();
        var orderId = $"order_{Guid.NewGuid():N}";
        var payId = $"pay_{Guid.NewGuid():N}";
        var seeded = await _fixture.InsertAwaitingPaymentAsync(orderId);
        var payload = Minimized("payment.captured", payId, orderId);
        var eventA = await _fixture.InsertWebhookAsync(
            "payment.captured",
            payload,
            seeded.PaymentId
        );
        var eventB = await _fixture.InsertWebhookAsync(
            "payment.captured",
            payload,
            seeded.PaymentId
        );
        try
        {
            var provider = new BarrierPaymentProvider(
                id =>
                    PaymentConcurrencySqlFixture.CapturedDetails(
                        id,
                        orderId,
                        seeded.Amount,
                        seeded.Currency
                    ),
                releaseAfterEntries: 2
            );

            await using var dbA = _fixture.CreateDbContext();
            await using var dbB = _fixture.CreateDbContext();
            var processorA = _fixture.CreateProcessor(dbA, provider);
            var processorB = _fixture.CreateProcessor(dbB, provider);

            var taskA = processorA.ProcessEventAsync(eventA);
            var taskB = processorB.ProcessEventAsync(eventB);

            // Both may claim independently (different event rows). Wait for overlapping fetches if both confirm.
            try
            {
                await provider.EnteredFetchTask.WaitAsync(TimeSpan.FromSeconds(5));
            }
            catch (TimeoutException)
            {
                // One path may finish without needing two fetches (claim/handler short-circuit).
            }

            provider.ReleaseFetch();
            var results = await Task.WhenAll(taskA, taskB);

            Assert.All(
                results,
                r =>
                    Assert.True(
                        r.Outcome
                            is WebhookProcessingOutcome.CompletedProcessed
                                or WebhookProcessingOutcome.CompletedIgnored
                                or WebhookProcessingOutcome.FailedPermanent
                                or WebhookProcessingOutcome.FailedRetryScheduled
                                or WebhookProcessingOutcome.LeaseLost
                                or WebhookProcessingOutcome.NoEventAvailable,
                        r.Outcome.ToString()
                    )
            );

            var payment = await _fixture.LoadPaymentAsync(seeded.PaymentId);
            var attempt = await _fixture.LoadAttemptAsync(seeded.AttemptId);
            Assert.Equal(PaymentStatus.Funded, payment!.Status);
            Assert.Equal(PaymentAttemptStatus.Succeeded, attempt!.Status);
            Assert.Equal(payId, attempt.ProviderPaymentId);
            Assert.Equal(1, await _fixture.CountAttemptsForPaymentAsync(seeded.PaymentId));

            var rowA = await _fixture.LoadWebhookAsync(eventA);
            var rowB = await _fixture.LoadWebhookAsync(eventB);
            Assert.Contains(
                rowA!.ProcessingStatus,
                new[]
                {
                    PaymentWebhookProcessingStatus.Processed,
                    PaymentWebhookProcessingStatus.Ignored,
                    PaymentWebhookProcessingStatus.Failed,
                }
            );
            Assert.Contains(
                rowB!.ProcessingStatus,
                new[]
                {
                    PaymentWebhookProcessingStatus.Processed,
                    PaymentWebhookProcessingStatus.Ignored,
                    PaymentWebhookProcessingStatus.Failed,
                }
            );
        }
        finally
        {
            await _fixture.CleanupAsync(seeded.PaymentId, new[] { eventA, eventB });
        }
    }

    [Fact]
    public async Task GroupF_OutOfOrder_FailedAndAuthorized_DoNotDowngrade()
    {
        _fixture.EnsureAvailable();
        var orderId = $"order_{Guid.NewGuid():N}";
        var payId = $"pay_{Guid.NewGuid():N}";
        var seeded = await _fixture.InsertAwaitingPaymentAsync(orderId);
        try
        {
            var provider = new BarrierPaymentProvider(id =>
                PaymentConcurrencySqlFixture.CapturedDetails(
                    id,
                    orderId,
                    seeded.Amount,
                    seeded.Currency
                )
            );

            await using var dbFund = _fixture.CreateDbContext();
            var fund = await _fixture
                .CreateConfirmationService(dbFund, provider)
                .ConfirmCapturedPaymentAsync(
                    new ConfirmCapturedPaymentCommand
                    {
                        PaymentId = seeded.PaymentId,
                        PaymentAttemptId = seeded.AttemptId,
                        ProviderPaymentId = payId,
                        ProviderOrderId = orderId,
                    }
                );
            Assert.True(fund.Succeeded);

            var failedId = await _fixture.InsertWebhookAsync(
                "payment.failed",
                Minimized("payment.failed", payId, orderId),
                seeded.PaymentId
            );
            var authorizedId = await _fixture.InsertWebhookAsync(
                "payment.authorized",
                Minimized("payment.authorized", payId, orderId),
                seeded.PaymentId
            );
            var dupCaptureId = await _fixture.InsertWebhookAsync(
                "payment.captured",
                Minimized("payment.captured", payId, orderId),
                seeded.PaymentId
            );

            await using var db1 = _fixture.CreateDbContext();
            await using var db2 = _fixture.CreateDbContext();
            await using var db3 = _fixture.CreateDbContext();
            var rFailed = await _fixture.CreateProcessor(db1, provider).ProcessEventAsync(failedId);
            var rAuth = await _fixture.CreateProcessor(db2, provider).ProcessEventAsync(authorizedId);
            var rDup = await _fixture.CreateProcessor(db3, provider).ProcessEventAsync(dupCaptureId);

            Assert.Equal(WebhookProcessingOutcome.CompletedIgnored, rFailed.Outcome);
            Assert.Equal(WebhookProcessingOutcome.CompletedIgnored, rAuth.Outcome);
            Assert.Equal(WebhookProcessingOutcome.CompletedProcessed, rDup.Outcome);

            var payment = await _fixture.LoadPaymentAsync(seeded.PaymentId);
            var attempt = await _fixture.LoadAttemptAsync(seeded.AttemptId);
            Assert.Equal(PaymentStatus.Funded, payment!.Status);
            Assert.Equal(PaymentAttemptStatus.Succeeded, attempt!.Status);
            Assert.Equal(payId, attempt.ProviderPaymentId);

            await _fixture.CleanupAsync(null, new[] { failedId, authorizedId, dupCaptureId });
        }
        finally
        {
            await _fixture.CleanupAsync(seeded.PaymentId);
        }
    }

    [Fact]
    public async Task GroupG_LeaseExpiryDuringProviderFetch_StaleOwnerCannotComplete()
    {
        _fixture.EnsureAvailable();
        var orderId = $"order_{Guid.NewGuid():N}";
        var payId = $"pay_{Guid.NewGuid():N}";
        var seeded = await _fixture.InsertAwaitingPaymentAsync(orderId);
        var eventId = await _fixture.InsertWebhookAsync(
            "payment.captured",
            Minimized("payment.captured", payId, orderId),
            seeded.PaymentId
        );
        try
        {
            var provider = new BarrierPaymentProvider(
                id =>
                    PaymentConcurrencySqlFixture.CapturedDetails(
                        id,
                        orderId,
                        seeded.Amount,
                        seeded.Currency
                    ),
                releaseAfterEntries: 1
            );

            await using var dbA = _fixture.CreateDbContext();
            var claimA = await _fixture
                .CreateWebhookRepository(dbA)
                .TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.NotNull(claimA);

            // Worker A starts confirmation (blocks in fetch).
            await using var dbConfirmA = _fixture.CreateDbContext();
            var confirmATask = _fixture
                .CreateConfirmationService(dbConfirmA, provider)
                .ConfirmCapturedPaymentAsync(
                    new ConfirmCapturedPaymentCommand
                    {
                        PaymentId = seeded.PaymentId,
                        PaymentAttemptId = seeded.AttemptId,
                        ProviderPaymentId = payId,
                        ProviderOrderId = orderId,
                    }
                );

            await provider.EnteredFetchTask.WaitAsync(TimeSpan.FromSeconds(5));
            await _fixture.ExpireWebhookLeaseAsync(eventId);

            await using var dbB = _fixture.CreateDbContext();
            var claimB = await _fixture
                .CreateWebhookRepository(dbB)
                .TryClaimAsync(eventId, WebhookProcessingRetryPolicy.LeaseMinutes);
            Assert.NotNull(claimB);
            Assert.NotEqual(claimA!.ClaimToken, claimB!.ClaimToken);

            provider.ReleaseFetch();
            var confirmA = await confirmATask;
            Assert.True(confirmA.Succeeded); // payment funding may still succeed (idempotent)

            await using var dbStale = _fixture.CreateDbContext();
            var staleRepo = _fixture.CreateWebhookRepository(dbStale);
            Assert.False(
                (await staleRepo.TryCompleteAsync(eventId, claimA.ClaimToken)).Succeeded
            );
            Assert.False(
                (
                    await staleRepo.TryMarkPermanentFailureAsync(
                        eventId,
                        claimA.ClaimToken,
                        "stale"
                    )
                ).Succeeded
            );

            // B owns lease — can complete after its own processing path.
            Assert.True(
                (await staleRepo.TryCompleteAsync(eventId, claimB.ClaimToken)).Succeeded
            );

            var payment = await _fixture.LoadPaymentAsync(seeded.PaymentId);
            Assert.Equal(PaymentStatus.Funded, payment!.Status);
            var row = await _fixture.LoadWebhookAsync(eventId);
            Assert.Equal(PaymentWebhookProcessingStatus.Processed, row!.ProcessingStatus);
            Assert.Null(row.ClaimToken);

            // Documented: Worker A still performed a provider fetch after lease loss.
            Assert.True(provider.FetchCount >= 1);
        }
        finally
        {
            await _fixture.CleanupAsync(seeded.PaymentId, new[] { eventId });
        }
    }

    private static string Minimized(string eventType, string? paymentId, string? orderId)
    {
        var payload = new Dictionary<string, object?>
        {
            ["event"] = eventType,
            ["payment_id"] = paymentId,
            ["order_id"] = orderId,
            ["entity_id"] = null,
        };
        return JsonSerializer.Serialize(payload);
    }
}
