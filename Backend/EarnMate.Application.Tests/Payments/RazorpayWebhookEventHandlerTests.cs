using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace EarnMate.Application.Tests.Payments;

public class RazorpayWebhookEventHandlerTests
{
    private const int PaymentId = 501;
    private const int AttemptId = 77;

    private readonly Mock<IPaymentAttemptRepository> _attempts = new();
    private readonly Mock<IPaymentRepository> _payments = new();
    private readonly Mock<IPaymentConfirmationService> _confirmation = new();
    private readonly Mock<IPaymentProvider> _provider = new();
    private readonly Mock<ITransferService> _transfers = new();
    private readonly RazorpayWebhookEventHandler _sut;

    public RazorpayWebhookEventHandlerTests()
    {
        _provider.SetupGet(p => p.ProviderName).Returns("Razorpay");
        _sut = new RazorpayWebhookEventHandler(
            new RazorpayWebhookPayloadParser(),
            _attempts.Object,
            _payments.Object,
            _confirmation.Object,
            _provider.Object,
            _transfers.Object,
            new Mock<IStudentPaymentAccountService>().Object,
            NullLogger<RazorpayWebhookEventHandler>.Instance
        );
    }

    [Fact]
    public async Task Captured_ValidIds_ResolvesAttempt_AndCallsConfirmationOnce()
    {
        SetupAttemptLookups(PendingAttempt());
        SetupPaymentExists();

        ConfirmCapturedPaymentCommand? command = null;
        _confirmation
            .Setup(c =>
                c.ConfirmCapturedPaymentAsync(
                    It.IsAny<ConfirmCapturedPaymentCommand>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<ConfirmCapturedPaymentCommand, CancellationToken>((cmd, _) => command = cmd)
            .ReturnsAsync(PaymentOperationResult.Ok(FundedResponse()));

        var result = await _sut.HandleMinimizedPayloadAsync(CapturedPayload());

        Assert.Equal(WebhookEventHandleOutcome.ConfirmationSucceeded, result.Outcome);
        Assert.Equal(PaymentId, result.PaymentId);
        Assert.Equal(AttemptId, result.PaymentAttemptId);
        Assert.NotNull(command);
        Assert.Equal(PaymentId, command!.PaymentId);
        Assert.Equal(AttemptId, command.PaymentAttemptId);
        Assert.Equal("pay_1", command.ProviderPaymentId);
        Assert.Equal("order_1", command.ProviderOrderId);
        _confirmation.Verify(
            c =>
                c.ConfirmCapturedPaymentAsync(
                    It.IsAny<ConfirmCapturedPaymentCommand>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task Captured_MissingPaymentId_DoesNotCallConfirmation()
    {
        var result = await _sut.HandleMinimizedPayloadAsync(
            """{"event":"payment.captured","payment_id":null,"order_id":"order_1","entity_id":null}"""
        );

        Assert.Equal(WebhookEventHandleOutcome.MissingIdentifiers, result.Outcome);
        VerifyConfirmationNever();
    }

    [Fact]
    public async Task Captured_MissingOrderId_DoesNotCallConfirmation()
    {
        var result = await _sut.HandleMinimizedPayloadAsync(
            """{"event":"payment.captured","payment_id":"pay_1","order_id":null,"entity_id":null}"""
        );

        Assert.Equal(WebhookEventHandleOutcome.MissingIdentifiers, result.Outcome);
        VerifyConfirmationNever();
    }

    [Fact]
    public async Task Captured_UnknownAttempt_ReturnsAttemptNotFound()
    {
        _attempts
            .Setup(a =>
                a.GetByProviderPaymentIdAsync("Razorpay", "pay_1", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((PaymentAttempt?)null);
        _attempts
            .Setup(a =>
                a.GetByProviderOrderIdAsync("Razorpay", "order_1", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((PaymentAttempt?)null);

        var result = await _sut.HandleMinimizedPayloadAsync(CapturedPayload());

        Assert.Equal(WebhookEventHandleOutcome.AttemptNotFound, result.Outcome);
        VerifyConfirmationNever();
    }

    [Fact]
    public async Task Captured_MismatchedAssociation_IsRejected()
    {
        var byPayment = PendingAttempt();
        byPayment.Id = 1;
        byPayment.ProviderPaymentId = "pay_1";
        byPayment.ProviderOrderId = "order_other";

        var byOrder = PendingAttempt();
        byOrder.Id = 2;
        byOrder.ProviderOrderId = "order_1";

        _attempts
            .Setup(a =>
                a.GetByProviderPaymentIdAsync("Razorpay", "pay_1", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(byPayment);
        _attempts
            .Setup(a =>
                a.GetByProviderOrderIdAsync("Razorpay", "order_1", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(byOrder);

        var result = await _sut.HandleMinimizedPayloadAsync(CapturedPayload());

        Assert.Equal(WebhookEventHandleOutcome.ConfirmationConflict, result.Outcome);
        VerifyConfirmationNever();
    }

    [Fact]
    public async Task Captured_MissingPaymentEntity_ReturnsPaymentNotFound()
    {
        SetupAttemptLookups(PendingAttempt());
        _payments
            .Setup(p => p.GetByIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Payment?)null);

        var result = await _sut.HandleMinimizedPayloadAsync(CapturedPayload());

        Assert.Equal(WebhookEventHandleOutcome.PaymentNotFound, result.Outcome);
        VerifyConfirmationNever();
    }

    [Fact]
    public async Task Authorized_NeverCallsConfirmation()
    {
        var result = await _sut.HandleMinimizedPayloadAsync(
            """{"event":"payment.authorized","payment_id":"pay_1","order_id":"order_1","entity_id":null}"""
        );

        Assert.Equal(WebhookEventHandleOutcome.IgnoredNonFunding, result.Outcome);
        VerifyConfirmationNever();
        _attempts.Verify(
            a =>
                a.GetByProviderOrderIdAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        _payments.Verify(
            p => p.UpdateAsync(It.IsAny<Payment>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Failed_NeverCallsConfirmation()
    {
        var result = await _sut.HandleMinimizedPayloadAsync(
            """{"event":"payment.failed","payment_id":"pay_1","order_id":"order_1","entity_id":null}"""
        );

        Assert.Equal(WebhookEventHandleOutcome.IgnoredNonFunding, result.Outcome);
        VerifyConfirmationNever();
    }

    [Fact]
    public async Task Failed_NeverMutatesFundedOrSucceeded()
    {
        var result = await _sut.HandleMinimizedPayloadAsync(
            """{"event":"payment.failed","payment_id":"pay_1","order_id":"order_1","entity_id":null}"""
        );

        Assert.Equal(WebhookEventHandleOutcome.IgnoredNonFunding, result.Outcome);
        Assert.Contains("never downgraded", result.Reason, StringComparison.OrdinalIgnoreCase);
        _attempts.Verify(
            a => a.UpdateAsync(It.IsAny<PaymentAttempt>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        _payments.Verify(
            p => p.UpdateAsync(It.IsAny<Payment>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        VerifyConfirmationNever();
    }

    [Fact]
    public async Task OrderPaid_AbsentPaymentId_ReturnsRequiresOrderPaymentResolution()
    {
        var result = await _sut.HandleMinimizedPayloadAsync(
            """{"event":"order.paid","payment_id":null,"order_id":"order_9","entity_id":"order_9"}"""
        );

        Assert.Equal(WebhookEventHandleOutcome.RequiresOrderPaymentResolution, result.Outcome);
        VerifyConfirmationNever();
        _attempts.Verify(
            a =>
                a.GetByProviderOrderIdAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task OrderPaid_NeverTreatsEntityIdAsPaymentId()
    {
        var result = await _sut.HandleMinimizedPayloadAsync(
            """{"event":"order.paid","payment_id":null,"order_id":"order_9","entity_id":"pay_lookalike"}"""
        );

        Assert.Equal(WebhookEventHandleOutcome.RequiresOrderPaymentResolution, result.Outcome);
        _confirmation.Verify(
            c =>
                c.ConfirmCapturedPaymentAsync(
                    It.Is<ConfirmCapturedPaymentCommand>(cmd =>
                        cmd.ProviderPaymentId == "pay_lookalike"
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        VerifyConfirmationNever();
    }

    [Fact]
    public async Task UnknownEvent_ReturnsUnsupportedEvent()
    {
        var result = await _sut.HandleMinimizedPayloadAsync(
            """{"event":"invoice.paid","payment_id":null,"order_id":null,"entity_id":null,"refund_id":null,"transfer_id":null}"""
        );

        Assert.Equal(WebhookEventHandleOutcome.UnsupportedEvent, result.Outcome);
        VerifyConfirmationNever();
    }

    [Fact]
    public async Task RefundProcessed_IsIgnoredWhenRefundsDisabled()
    {
        var result = await _sut.HandleMinimizedPayloadAsync(
            """{"event":"refund.processed","payment_id":"pay_1","order_id":null,"entity_id":null,"refund_id":"rfnd_1"}"""
        );

        Assert.Equal(WebhookEventHandleOutcome.IgnoredNonFunding, result.Outcome);
        Assert.Equal("Refunds are disabled.", result.Reason);
        VerifyConfirmationNever();
    }

    [Fact]
    public async Task DuplicateCaptured_IsIdempotentThroughSharedConfirmation()
    {
        var attempt = PendingAttempt();
        attempt.Status = PaymentAttemptStatus.Succeeded;
        attempt.ProviderPaymentId = "pay_1";
        SetupAttemptLookups(attempt);
        SetupPaymentExists(status: PaymentStatus.Funded);

        _confirmation
            .Setup(c =>
                c.ConfirmCapturedPaymentAsync(
                    It.IsAny<ConfirmCapturedPaymentCommand>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(PaymentOperationResult.Ok(FundedResponse()));

        var result = await _sut.HandleMinimizedPayloadAsync(CapturedPayload());

        Assert.Equal(WebhookEventHandleOutcome.ConfirmationSucceeded, result.Outcome);
        _confirmation.Verify(
            c =>
                c.ConfirmCapturedPaymentAsync(
                    It.Is<ConfirmCapturedPaymentCommand>(cmd =>
                        cmd.PaymentId == PaymentId
                        && cmd.PaymentAttemptId == AttemptId
                        && cmd.ProviderPaymentId == "pay_1"
                        && cmd.ProviderOrderId == "order_1"
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task ConfirmationConflict_IsMappedToTypedOutcome()
    {
        SetupAttemptLookups(PendingAttempt());
        SetupPaymentExists();

        _confirmation
            .Setup(c =>
                c.ConfirmCapturedPaymentAsync(
                    It.IsAny<ConfirmCapturedPaymentCommand>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(PaymentOperationResult.Conflicted("Provider payment already linked."));

        var result = await _sut.HandleMinimizedPayloadAsync(CapturedPayload());

        Assert.Equal(WebhookEventHandleOutcome.ConfirmationConflict, result.Outcome);
        Assert.Equal(PaymentId, result.PaymentId);
        Assert.Equal(AttemptId, result.PaymentAttemptId);
    }

    [Fact]
    public async Task UnexpectedRepositoryException_IsNotSwallowed()
    {
        _attempts
            .Setup(a =>
                a.GetByProviderPaymentIdAsync("Razorpay", "pay_1", It.IsAny<CancellationToken>())
            )
            .ThrowsAsync(new InvalidOperationException("db unavailable"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _sut.HandleMinimizedPayloadAsync(CapturedPayload())
        );

        VerifyConfirmationNever();
    }

    private void SetupAttemptLookups(PaymentAttempt attempt)
    {
        _attempts
            .Setup(a =>
                a.GetByProviderPaymentIdAsync("Razorpay", "pay_1", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(attempt.ProviderPaymentId is null ? null : attempt);
        _attempts
            .Setup(a =>
                a.GetByProviderOrderIdAsync("Razorpay", "order_1", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(attempt);
    }

    private void SetupPaymentExists(PaymentStatus status = PaymentStatus.Pending)
    {
        _payments
            .Setup(p => p.GetByIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new Payment
                {
                    Id = PaymentId,
                    ShiftId = 1,
                    EmployerUserId = 10,
                    SlotNumber = 1,
                    Amount = 150m,
                    Currency = "INR",
                    Provider = "Razorpay",
                    Status = status,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                }
            );
    }

    private void VerifyConfirmationNever()
    {
        _confirmation.Verify(
            c =>
                c.ConfirmCapturedPaymentAsync(
                    It.IsAny<ConfirmCapturedPaymentCommand>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    private static string CapturedPayload() =>
        """{"event":"payment.captured","payment_id":"pay_1","order_id":"order_1","entity_id":null}""";

    private static PaymentAttempt PendingAttempt() =>
        new()
        {
            Id = AttemptId,
            PaymentId = PaymentId,
            AttemptNumber = 1,
            Provider = "Razorpay",
            IdempotencyKey = "idem-1",
            ProviderOrderId = "order_1",
            Status = PaymentAttemptStatus.Pending,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

    private static PaymentResponse FundedResponse() =>
        new()
        {
            Id = PaymentId,
            ShiftId = 1,
            EmployerUserId = 10,
            SlotNumber = 1,
            Amount = 150m,
            Currency = "INR",
            Provider = "Razorpay",
            Status = PaymentStatus.Funded,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            PaidAt = DateTime.UtcNow,
        };
}
