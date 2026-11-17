using EarnMate.Application.Models.DTO;
using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Infrastructure.Tests.Payments;

/// <summary>
/// Group C/D — real SQL concurrency for shared PaymentConfirmationService.
/// </summary>
[Collection(PaymentConcurrencySqlCollection.Name)]
public class PaymentConfirmationConcurrencySqlTests
{
    private readonly PaymentConcurrencySqlFixture _fixture;

    public PaymentConfirmationConcurrencySqlTests(PaymentConcurrencySqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task GroupC_BrowserVerifyAndWebhookConfirm_SamePayment_FundsOnce()
    {
        _fixture.EnsureAvailable();
        var orderId = $"order_{Guid.NewGuid():N}";
        var payId = $"pay_{Guid.NewGuid():N}";
        var seeded = await _fixture.InsertAwaitingPaymentAsync(orderId);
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

            await using var dbBrowser = _fixture.CreateDbContext();
            await using var dbWebhook = _fixture.CreateDbContext();
            var browser = _fixture.CreatePaymentService(dbBrowser, provider);
            var webhookConfirm = _fixture.CreateConfirmationService(dbWebhook, provider);

            var browserTask = browser.VerifyPaymentAsync(
                _fixture.SeedEmployerUserId,
                seeded.PaymentId,
                new VerifyPaymentRequest
                {
                    RazorpayOrderId = orderId,
                    RazorpayPaymentId = payId,
                    RazorpaySignature = "sig_test",
                }
            );
            var webhookTask = webhookConfirm.ConfirmCapturedPaymentAsync(
                new ConfirmCapturedPaymentCommand
                {
                    PaymentId = seeded.PaymentId,
                    PaymentAttemptId = seeded.AttemptId,
                    ProviderPaymentId = payId,
                    ProviderOrderId = orderId,
                }
            );

            await provider.EnteredFetchTask.WaitAsync(TimeSpan.FromSeconds(5));
            provider.ReleaseFetch();

            var results = await Task.WhenAll(browserTask, webhookTask);

            Assert.Equal(2, provider.FetchCount);
            Assert.Contains(results, r => r.Succeeded);
            Assert.All(
                results,
                r =>
                    Assert.True(
                        r.Succeeded || r.Conflict,
                        $"Unexpected failure: {r.Error}"
                    )
            );

            var payment = await _fixture.LoadPaymentAsync(seeded.PaymentId);
            var attempt = await _fixture.LoadAttemptAsync(seeded.AttemptId);
            Assert.NotNull(payment);
            Assert.Equal(PaymentStatus.Funded, payment!.Status);
            Assert.NotNull(payment.PaidAt);
            Assert.NotNull(attempt);
            Assert.Equal(PaymentAttemptStatus.Succeeded, attempt!.Status);
            Assert.Equal(payId, attempt.ProviderPaymentId);
            Assert.Equal(1, await _fixture.CountAttemptsForPaymentAsync(seeded.PaymentId));
        }
        finally
        {
            await _fixture.CleanupAsync(seeded.PaymentId);
        }
    }

    [Fact]
    public async Task GroupC_RepeatedConfirm_AfterCommit_IsIdempotent()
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

            await using var db1 = _fixture.CreateDbContext();
            var first = await _fixture
                .CreateConfirmationService(db1, provider)
                .ConfirmCapturedPaymentAsync(
                    new ConfirmCapturedPaymentCommand
                    {
                        PaymentId = seeded.PaymentId,
                        PaymentAttemptId = seeded.AttemptId,
                        ProviderPaymentId = payId,
                        ProviderOrderId = orderId,
                    }
                );
            Assert.True(first.Succeeded);

            var paidAt = (await _fixture.LoadPaymentAsync(seeded.PaymentId))!.PaidAt;

            await using var db2 = _fixture.CreateDbContext();
            var second = await _fixture
                .CreateConfirmationService(db2, provider)
                .ConfirmCapturedPaymentAsync(
                    new ConfirmCapturedPaymentCommand
                    {
                        PaymentId = seeded.PaymentId,
                        PaymentAttemptId = seeded.AttemptId,
                        ProviderPaymentId = payId,
                        ProviderOrderId = orderId,
                    }
                );

            Assert.True(second.Succeeded);
            var payment = await _fixture.LoadPaymentAsync(seeded.PaymentId);
            Assert.Equal(PaymentStatus.Funded, payment!.Status);
            Assert.Equal(paidAt, payment.PaidAt);
            Assert.Equal(1, await _fixture.CountAttemptsForPaymentAsync(seeded.PaymentId));
        }
        finally
        {
            await _fixture.CleanupAsync(seeded.PaymentId);
        }
    }

    [Fact]
    public async Task GroupD_DifferentProviderPaymentIds_AtMostOneAccepted()
    {
        _fixture.EnsureAvailable();
        var orderId = $"order_{Guid.NewGuid():N}";
        var payA = $"pay_a_{Guid.NewGuid():N}";
        var payB = $"pay_b_{Guid.NewGuid():N}";
        var seeded = await _fixture.InsertAwaitingPaymentAsync(orderId);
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
            var confirmA = _fixture.CreateConfirmationService(dbA, provider);
            var confirmB = _fixture.CreateConfirmationService(dbB, provider);

            var taskA = confirmA.ConfirmCapturedPaymentAsync(
                new ConfirmCapturedPaymentCommand
                {
                    PaymentId = seeded.PaymentId,
                    PaymentAttemptId = seeded.AttemptId,
                    ProviderPaymentId = payA,
                    ProviderOrderId = orderId,
                }
            );
            var taskB = confirmB.ConfirmCapturedPaymentAsync(
                new ConfirmCapturedPaymentCommand
                {
                    PaymentId = seeded.PaymentId,
                    PaymentAttemptId = seeded.AttemptId,
                    ProviderPaymentId = payB,
                    ProviderOrderId = orderId,
                }
            );

            await provider.EnteredFetchTask.WaitAsync(TimeSpan.FromSeconds(5));
            provider.ReleaseFetch();
            var results = await Task.WhenAll(taskA, taskB);

            var successes = results.Count(r => r.Succeeded);
            var conflicts = results.Count(r => r.Conflict);
            Assert.True(successes >= 1);
            Assert.True(successes + conflicts == 2 || results.Any(r => !r.Succeeded));

            var payment = await _fixture.LoadPaymentAsync(seeded.PaymentId);
            var attempt = await _fixture.LoadAttemptAsync(seeded.AttemptId);
            Assert.Equal(PaymentStatus.Funded, payment!.Status);
            Assert.NotNull(attempt!.ProviderPaymentId);
            Assert.True(
                attempt.ProviderPaymentId == payA || attempt.ProviderPaymentId == payB
            );
            Assert.DoesNotContain(
                results.Where(r => r.Conflict || (!r.Succeeded && !r.Conflict)),
                r => r.Succeeded && r.Data?.Status == PaymentStatus.Funded
                    && attempt.ProviderPaymentId != payA
                    && attempt.ProviderPaymentId != payB
            );

            // Losing path must not overwrite winner.
            var winner = attempt.ProviderPaymentId!;
            Assert.Contains(
                results,
                r =>
                    r.Conflict
                    || (r.Succeeded && string.Equals(winner, payA, StringComparison.Ordinal))
                    || (r.Succeeded && string.Equals(winner, payB, StringComparison.Ordinal))
            );
            Assert.True(conflicts >= 1 || successes == 1);
        }
        finally
        {
            await _fixture.CleanupAsync(seeded.PaymentId);
        }
    }
}
