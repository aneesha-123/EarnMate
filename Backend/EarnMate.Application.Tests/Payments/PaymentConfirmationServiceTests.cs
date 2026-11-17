using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace EarnMate.Application.Tests.Payments;

public class PaymentConfirmationServiceTests
{
    private const int PaymentId = 501;
    private const int AttemptId = 77;

    private readonly Mock<IPaymentRepository> _payments = new();
    private readonly Mock<IPaymentAttemptRepository> _attempts = new();
    private readonly Mock<IPaymentProvider> _provider = new();
    private readonly PaymentConfirmationService _sut;

    public PaymentConfirmationServiceTests()
    {
        _provider.SetupGet(p => p.ProviderName).Returns("Razorpay");
        _sut = new PaymentConfirmationService(
            _payments.Object,
            _attempts.Object,
            _provider.Object,
            NullLogger<PaymentConfirmationService>.Instance
        );
    }

    [Fact]
    public async Task Confirm_Captured_FundsPayment()
    {
        var payment = AwaitingPayment();
        var attempt = Attempt(PaymentAttemptStatus.Pending);
        SetupPaymentAndAttempt(payment, attempt);
        SetupCapturedFetch();
        SetupNoOtherProviderPayment();
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());

        var result = await _sut.ConfirmCapturedPaymentAsync(Command());

        Assert.True(result.Succeeded);
        Assert.Equal(PaymentStatus.Funded, payment.Status);
        Assert.Equal(PaymentAttemptStatus.Succeeded, attempt.Status);
        Assert.Equal("pay_1", attempt.ProviderPaymentId);
        Assert.NotNull(payment.PaidAt);
    }

    [Theory]
    [InlineData(PaymentAttemptStatus.Created)]
    [InlineData(PaymentAttemptStatus.Pending)]
    [InlineData(PaymentAttemptStatus.TimedOut)]
    public async Task Confirm_EligibleAttemptStatuses_CanFund(PaymentAttemptStatus status)
    {
        var payment = AwaitingPayment();
        var attempt = Attempt(status);
        SetupPaymentAndAttempt(payment, attempt);
        SetupCapturedFetch();
        SetupNoOtherProviderPayment();
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());

        var result = await _sut.ConfirmCapturedPaymentAsync(Command());

        Assert.True(result.Succeeded);
        Assert.Equal(PaymentStatus.Funded, payment.Status);
    }

    [Theory]
    [InlineData(PaymentAttemptStatus.Failed)]
    [InlineData(PaymentAttemptStatus.Cancelled)]
    public async Task Confirm_RejectedAttemptStatuses_CannotFund(PaymentAttemptStatus status)
    {
        var payment = AwaitingPayment();
        var attempt = Attempt(status);
        SetupPaymentAndAttempt(payment, attempt);

        var result = await _sut.ConfirmCapturedPaymentAsync(Command());

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentStatus.AwaitingProviderConfirmation, payment.Status);
        _provider.Verify(
            p => p.FetchPaymentAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Confirm_SucceededAttempt_SameProviderPayment_CanRepairFunding()
    {
        var payment = AwaitingPayment();
        var attempt = Attempt(PaymentAttemptStatus.Succeeded);
        attempt.ProviderPaymentId = "pay_1";
        SetupPaymentAndAttempt(payment, attempt);
        SetupCapturedFetch();
        SetupNoOtherProviderPayment();
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());

        var result = await _sut.ConfirmCapturedPaymentAsync(Command());

        Assert.True(result.Succeeded);
        Assert.Equal(PaymentStatus.Funded, payment.Status);
    }

    [Fact]
    public async Task Confirm_AmountMismatch_Rejected()
    {
        var payment = AwaitingPayment();
        var attempt = Attempt(PaymentAttemptStatus.Pending);
        SetupPaymentAndAttempt(payment, attempt);
        SetupCapturedFetch(amountSubunits: 999);
        SetupNoOtherProviderPayment();

        var result = await _sut.ConfirmCapturedPaymentAsync(Command());

        Assert.False(result.Succeeded);
        Assert.Contains("amount", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Confirm_CurrencyMismatch_Rejected()
    {
        var payment = AwaitingPayment();
        var attempt = Attempt(PaymentAttemptStatus.Pending);
        SetupPaymentAndAttempt(payment, attempt);
        SetupCapturedFetch(currency: "USD");
        SetupNoOtherProviderPayment();

        var result = await _sut.ConfirmCapturedPaymentAsync(Command());

        Assert.False(result.Succeeded);
        Assert.Contains("currency", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Confirm_FetchedPaymentIdMismatch_Rejected()
    {
        var payment = AwaitingPayment();
        var attempt = Attempt(PaymentAttemptStatus.Pending);
        SetupPaymentAndAttempt(payment, attempt);
        SetupCapturedFetch(providerPaymentId: "pay_other");
        SetupNoOtherProviderPayment();

        var result = await _sut.ConfirmCapturedPaymentAsync(Command());

        Assert.False(result.Succeeded);
        Assert.Contains("payment id", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Confirm_OrderIdMismatch_Rejected()
    {
        var payment = AwaitingPayment();
        var attempt = Attempt(PaymentAttemptStatus.Pending);
        SetupPaymentAndAttempt(payment, attempt);
        SetupCapturedFetch(providerOrderId: "order_other");
        SetupNoOtherProviderPayment();

        var result = await _sut.ConfirmCapturedPaymentAsync(Command());

        Assert.False(result.Succeeded);
        Assert.Contains("order", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Confirm_NonCaptured_Rejected()
    {
        var payment = AwaitingPayment();
        var attempt = Attempt(PaymentAttemptStatus.Pending);
        SetupPaymentAndAttempt(payment, attempt);
        _provider
            .Setup(p => p.FetchPaymentAsync("pay_1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new ProviderPaymentDetails
                {
                    ProviderPaymentId = "pay_1",
                    ProviderOrderId = "order_1",
                    AmountSubunits = 15000,
                    Currency = "INR",
                    Status = "authorized",
                    Captured = false,
                }
            );
        SetupNoOtherProviderPayment();

        var result = await _sut.ConfirmCapturedPaymentAsync(Command());

        Assert.False(result.Succeeded);
        Assert.Contains("captured", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Confirm_WrongAttemptAssociation_Rejected()
    {
        var payment = AwaitingPayment();
        var attempt = Attempt(PaymentAttemptStatus.Pending);
        attempt.PaymentId = 999;
        SetupPaymentAndAttempt(payment, attempt);

        var result = await _sut.ConfirmCapturedPaymentAsync(Command());

        Assert.False(result.Succeeded);
        Assert.Contains("belong", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Confirm_WrongProvider_Rejected()
    {
        var payment = AwaitingPayment();
        var attempt = Attempt(PaymentAttemptStatus.Pending);
        attempt.Provider = "Stripe";
        SetupPaymentAndAttempt(payment, attempt);

        var result = await _sut.ConfirmCapturedPaymentAsync(Command());

        Assert.False(result.Succeeded);
        Assert.Contains("Razorpay", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Confirm_AlreadyFunded_SameProviderPayment_Idempotent()
    {
        var payment = AwaitingPayment();
        payment.Status = PaymentStatus.Funded;
        payment.PaidAt = DateTime.UtcNow;
        var attempt = Attempt(PaymentAttemptStatus.Succeeded);
        attempt.ProviderPaymentId = "pay_1";
        SetupPaymentAndAttempt(payment, attempt);
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { attempt });

        var result = await _sut.ConfirmCapturedPaymentAsync(Command());

        Assert.True(result.Succeeded);
        _provider.Verify(
            p => p.FetchPaymentAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Confirm_AlreadyFunded_DifferentProviderPayment_Conflict()
    {
        var payment = AwaitingPayment();
        payment.Status = PaymentStatus.Funded;
        var attempt = Attempt(PaymentAttemptStatus.Succeeded);
        attempt.ProviderPaymentId = "pay_other";
        SetupPaymentAndAttempt(payment, attempt);
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { attempt });

        var result = await _sut.ConfirmCapturedPaymentAsync(Command());

        Assert.True(result.Conflict);
    }

    [Fact]
    public async Task Confirm_ProviderPaymentLinkedToOtherAttempt_Conflict()
    {
        var payment = AwaitingPayment();
        var attempt = Attempt(PaymentAttemptStatus.Pending);
        SetupPaymentAndAttempt(payment, attempt);
        _attempts
            .Setup(a =>
                a.GetByProviderPaymentIdAsync("Razorpay", "pay_1", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                new PaymentAttempt
                {
                    Id = 999,
                    PaymentId = 888,
                    Provider = "Razorpay",
                    ProviderPaymentId = "pay_1",
                    Status = PaymentAttemptStatus.Succeeded,
                }
            );

        var result = await _sut.ConfirmCapturedPaymentAsync(Command());

        Assert.True(result.Conflict);
        _provider.Verify(
            p => p.FetchPaymentAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Confirm_RepeatedSuccessfulConfirm_IdempotentViaFunded()
    {
        var payment = AwaitingPayment();
        var attempt = Attempt(PaymentAttemptStatus.Pending);
        SetupPaymentAndAttempt(payment, attempt);
        SetupCapturedFetch();
        SetupNoOtherProviderPayment();
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());

        Assert.True((await _sut.ConfirmCapturedPaymentAsync(Command())).Succeeded);

        payment.Status = PaymentStatus.Funded;
        attempt.Status = PaymentAttemptStatus.Succeeded;
        attempt.ProviderPaymentId = "pay_1";
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { attempt });

        var second = await _sut.ConfirmCapturedPaymentAsync(Command());
        Assert.True(second.Succeeded);
    }

    [Fact]
    public async Task Confirm_ConcurrencyConflict_SameFunding_ReturnsIdempotentSuccess()
    {
        var payment = AwaitingPayment();
        var attempt = Attempt(PaymentAttemptStatus.Pending);
        SetupPaymentAndAttempt(payment, attempt);
        SetupCapturedFetch();
        SetupNoOtherProviderPayment();

        var funded = AwaitingPayment();
        funded.Status = PaymentStatus.Funded;
        funded.PaidAt = DateTime.UtcNow;
        var succeededAttempt = Attempt(PaymentAttemptStatus.Succeeded);
        succeededAttempt.ProviderPaymentId = "pay_1";

        _payments
            .SetupSequence(p => p.GetByIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment)
            .ReturnsAsync(funded);
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                PaymentSaveResult.ConcurrencyConflict(new InvalidOperationException("conflict"))
            );
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { succeededAttempt });

        var result = await _sut.ConfirmCapturedPaymentAsync(Command());

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task Confirm_UniqueConstraint_ConflictWhenNotSameFunding()
    {
        var payment = AwaitingPayment();
        var persistedSnapshot = AwaitingPayment();
        var attempt = Attempt(PaymentAttemptStatus.Pending);
        SetupPaymentAndAttempt(payment, attempt);
        SetupCapturedFetch();
        SetupNoOtherProviderPayment();
        _payments
            .SetupSequence(p => p.GetByIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment)
            .ReturnsAsync(persistedSnapshot);
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<PaymentAttempt>());
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                PaymentSaveResult.UniqueConstraintViolation(
                    new InvalidOperationException("unique")
                )
            );

        var result = await _sut.ConfirmCapturedPaymentAsync(Command());

        Assert.True(result.Conflict);
    }

    [Fact]
    public async Task Confirm_ProviderFetchFailure_NotFunded()
    {
        var payment = AwaitingPayment();
        var attempt = Attempt(PaymentAttemptStatus.Pending);
        SetupPaymentAndAttempt(payment, attempt);
        SetupNoOtherProviderPayment();
        _provider
            .Setup(p => p.FetchPaymentAsync("pay_1", It.IsAny<CancellationToken>()))
            .ReturnsAsync((ProviderPaymentDetails?)null);

        var result = await _sut.ConfirmCapturedPaymentAsync(Command());

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentStatus.AwaitingProviderConfirmation, payment.Status);
    }

    [Fact]
    public async Task Confirm_DatabaseFailure_Throws()
    {
        var payment = AwaitingPayment();
        var attempt = Attempt(PaymentAttemptStatus.Pending);
        SetupPaymentAndAttempt(payment, attempt);
        SetupCapturedFetch();
        SetupNoOtherProviderPayment();
        var ex = new InvalidOperationException("db down");
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Failed(ex));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _sut.ConfirmCapturedPaymentAsync(Command())
        );
    }

    [Fact]
    public void Eligibility_DocumentsUnresolvedStatuses()
    {
        Assert.True(
            PaymentAttemptConfirmationEligibility.CanReceiveNewCapture(
                PaymentAttemptStatus.TimedOut
            )
        );
        Assert.True(
            PaymentAttemptConfirmationEligibility.IsTerminalRejection(PaymentAttemptStatus.Failed)
        );
        Assert.True(
            PaymentAttemptConfirmationEligibility.IsAlreadySucceeded(
                PaymentAttemptStatus.Succeeded
            )
        );
    }

    private void SetupPaymentAndAttempt(Payment payment, PaymentAttempt attempt)
    {
        _payments
            .Setup(p => p.GetByIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);
        _attempts
            .Setup(a => a.GetByIdAsync(AttemptId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(attempt);
    }

    private void SetupCapturedFetch(
        string providerPaymentId = "pay_1",
        string providerOrderId = "order_1",
        long amountSubunits = 15000,
        string currency = "INR"
    )
    {
        _provider
            .Setup(p => p.FetchPaymentAsync("pay_1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new ProviderPaymentDetails
                {
                    ProviderPaymentId = providerPaymentId,
                    ProviderOrderId = providerOrderId,
                    AmountSubunits = amountSubunits,
                    Currency = currency,
                    Status = "captured",
                    Captured = true,
                }
            );
    }

    private void SetupNoOtherProviderPayment()
    {
        _attempts
            .Setup(a =>
                a.GetByProviderPaymentIdAsync("Razorpay", "pay_1", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((PaymentAttempt?)null);
    }

    private static ConfirmCapturedPaymentCommand Command() =>
        new()
        {
            PaymentId = PaymentId,
            PaymentAttemptId = AttemptId,
            ProviderPaymentId = "pay_1",
            ProviderOrderId = "order_1",
        };

    private static Payment AwaitingPayment() =>
        new()
        {
            Id = PaymentId,
            ShiftId = 100,
            EmployerUserId = 10,
            SlotNumber = 1,
            Amount = 150m,
            Currency = "INR",
            Provider = "Razorpay",
            Status = PaymentStatus.AwaitingProviderConfirmation,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

    private static PaymentAttempt Attempt(PaymentAttemptStatus status) =>
        new()
        {
            Id = AttemptId,
            PaymentId = PaymentId,
            AttemptNumber = 1,
            Provider = "Razorpay",
            IdempotencyKey = "idem-1",
            ProviderOrderId = "order_1",
            Status = status,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
}
