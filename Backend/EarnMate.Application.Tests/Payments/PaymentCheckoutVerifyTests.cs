using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Domain.Entities.Shift;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace EarnMate.Application.Tests.Payments;

public class PaymentCheckoutVerifyTests
{
    private const int EmployerUserId = 10;
    private const int OtherEmployerUserId = 99;
    private const int ShiftId = 100;
    private const int PaymentId = 501;
    private const string IdempotencyKey = "idem-checkout-1";

    private readonly Mock<IPaymentRepository> _payments = new();
    private readonly Mock<IPaymentAttemptRepository> _attempts = new();
    private readonly Mock<IShiftRepository> _shifts = new();
    private readonly Mock<IPaymentProvider> _provider = new();
    private readonly PaymentService _sut;

    public PaymentCheckoutVerifyTests()
    {
        _provider.SetupGet(p => p.ProviderName).Returns("Razorpay");
        _provider.SetupGet(p => p.PublicKeyId).Returns("rzp_test_public");
        var confirmation = new PaymentConfirmationService(
            _payments.Object,
            _attempts.Object,
            _provider.Object,
            NullLogger<PaymentConfirmationService>.Instance
        );
        _sut = new PaymentService(
            _payments.Object,
            _attempts.Object,
            _shifts.Object,
            _provider.Object,
            confirmation,
            NullLogger<PaymentService>.Instance
        );
    }

    [Fact]
    public async Task Checkout_ValidPending_CreatesOrderAndAwaitingConfirmation()
    {
        var payment = PendingPayment();
        var shift = DraftShift();
        SetupOwnedPayment(payment, shift);
        _attempts
            .Setup(a => a.GetByIdempotencyKeyAsync(IdempotencyKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync((PaymentAttempt?)null);
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<PaymentAttempt>());
        _attempts
            .Setup(a => a.AddAsync(It.IsAny<PaymentAttempt>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Callback<PaymentAttempt, CancellationToken>((attempt, _) => attempt.Id = 900);
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());
        _provider
            .Setup(p => p.CreateOrderAsync(It.IsAny<ProviderOrderCreateRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new ProviderOrderCreateResult
                {
                    Succeeded = true,
                    ProviderOrderId = "order_abc",
                    AmountSubunits = 15000,
                    Currency = "INR",
                }
            );

        var result = await _sut.StartCheckoutAsync(EmployerUserId, PaymentId, IdempotencyKey);

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Data);
        Assert.Equal("order_abc", result.Data!.ProviderOrderId);
        Assert.Equal("rzp_test_public", result.Data.RazorpayKeyId);
        Assert.Equal(150m, result.Data.Amount);
        Assert.Equal("INR", result.Data.Currency);
        Assert.Equal(PaymentStatus.AwaitingProviderConfirmation.ToString(), result.Data.Status);
        Assert.Equal(PaymentStatus.AwaitingProviderConfirmation, payment.Status);
        _provider.Verify(
            p =>
                p.CreateOrderAsync(
                    It.Is<ProviderOrderCreateRequest>(request =>
                        request.AmountSubunits == 15000 && request.Currency == "INR"
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task Checkout_OtherEmployer_ReturnsMissing()
    {
        var payment = PendingPayment();
        payment.EmployerUserId = OtherEmployerUserId;
        _payments
            .Setup(p => p.GetByIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);

        var result = await _sut.StartCheckoutAsync(EmployerUserId, PaymentId, IdempotencyKey);

        Assert.True(result.NotFound);
        _provider.Verify(
            p => p.CreateOrderAsync(It.IsAny<ProviderOrderCreateRequest>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Checkout_PublishedShift_Rejected()
    {
        var payment = PendingPayment();
        var shift = DraftShift();
        shift.Status = ShiftStatus.Published;
        SetupOwnedPayment(payment, shift);

        var result = await _sut.StartCheckoutAsync(EmployerUserId, PaymentId, IdempotencyKey);

        Assert.False(result.Succeeded);
        Assert.Contains("draft", result.Error, StringComparison.OrdinalIgnoreCase);
        _provider.Verify(
            p => p.CreateOrderAsync(It.IsAny<ProviderOrderCreateRequest>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Checkout_FundedPayment_Rejected()
    {
        var payment = PendingPayment();
        payment.Status = PaymentStatus.Funded;
        payment.PaidAt = DateTime.UtcNow;
        var shift = DraftShift();
        SetupOwnedPayment(payment, shift);

        var result = await _sut.StartCheckoutAsync(EmployerUserId, PaymentId, IdempotencyKey);

        Assert.True(result.Conflict);
        Assert.Contains("already funded", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Checkout_SameIdempotencyKey_ReturnsExistingAttempt()
    {
        var payment = PendingPayment();
        payment.Status = PaymentStatus.AwaitingProviderConfirmation;
        var shift = DraftShift();
        SetupOwnedPayment(payment, shift);
        var existing = new PaymentAttempt
        {
            Id = 11,
            PaymentId = PaymentId,
            AttemptNumber = 1,
            IdempotencyKey = IdempotencyKey,
            ProviderOrderId = "order_existing",
            Status = PaymentAttemptStatus.Pending,
            Provider = "Razorpay",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        _attempts
            .Setup(a => a.GetByIdempotencyKeyAsync(IdempotencyKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        var result = await _sut.StartCheckoutAsync(EmployerUserId, PaymentId, IdempotencyKey);

        Assert.True(result.Succeeded);
        Assert.Equal("order_existing", result.Data!.ProviderOrderId);
        _provider.Verify(
            p => p.CreateOrderAsync(It.IsAny<ProviderOrderCreateRequest>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Checkout_DifferentKey_ReusesActiveOrderWithoutCreatingAnother()
    {
        var payment = PendingPayment();
        payment.Status = PaymentStatus.AwaitingProviderConfirmation;
        var shift = DraftShift();
        SetupOwnedPayment(payment, shift);
        _attempts
            .Setup(a => a.GetByIdempotencyKeyAsync("other-key", It.IsAny<CancellationToken>()))
            .ReturnsAsync((PaymentAttempt?)null);
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new[]
                {
                    new PaymentAttempt
                    {
                        Id = 12,
                        PaymentId = PaymentId,
                        AttemptNumber = 1,
                        IdempotencyKey = IdempotencyKey,
                        ProviderOrderId = "order_active",
                        Status = PaymentAttemptStatus.Pending,
                        Provider = "Razorpay",
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                    },
                }
            );

        var result = await _sut.StartCheckoutAsync(EmployerUserId, PaymentId, "other-key");

        Assert.True(result.Succeeded);
        Assert.Equal("order_active", result.Data!.ProviderOrderId);
        _provider.Verify(
            p => p.CreateOrderAsync(It.IsAny<ProviderOrderCreateRequest>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        _attempts.Verify(
            a => a.AddAsync(It.IsAny<PaymentAttempt>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Checkout_ProviderTimeout_MarksTimedOut_AndBlocksBlindRetry()
    {
        var payment = PendingPayment();
        var shift = DraftShift();
        SetupOwnedPayment(payment, shift);
        _attempts
            .Setup(a => a.GetByIdempotencyKeyAsync(IdempotencyKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync((PaymentAttempt?)null);
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<PaymentAttempt>());
        PaymentAttempt? saved = null;
        _attempts
            .Setup(a => a.AddAsync(It.IsAny<PaymentAttempt>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Callback<PaymentAttempt, CancellationToken>(
                (attempt, _) =>
                {
                    attempt.Id = 44;
                    saved = attempt;
                }
            );
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());
        _provider
            .Setup(p => p.CreateOrderAsync(It.IsAny<ProviderOrderCreateRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new ProviderOrderCreateResult
                {
                    Succeeded = false,
                    IsAmbiguousFailure = true,
                    ErrorCode = "provider_timeout",
                    ErrorMessage = "timed out ambiguously",
                }
            );

        var result = await _sut.StartCheckoutAsync(EmployerUserId, PaymentId, IdempotencyKey);

        Assert.True(result.Conflict);
        Assert.NotNull(saved);
        Assert.Equal(PaymentAttemptStatus.TimedOut, saved!.Status);
        Assert.Equal(PaymentStatus.Pending, payment.Status);

        _attempts
            .Setup(a => a.GetByIdempotencyKeyAsync("retry-key", It.IsAny<CancellationToken>()))
            .ReturnsAsync((PaymentAttempt?)null);
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { saved });

        var retry = await _sut.StartCheckoutAsync(EmployerUserId, PaymentId, "retry-key");
        Assert.True(retry.Conflict);
        Assert.Contains("unresolved", retry.Error, StringComparison.OrdinalIgnoreCase);
        _provider.Verify(
            p => p.CreateOrderAsync(It.IsAny<ProviderOrderCreateRequest>(), It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task Checkout_UsesDatabaseAmount_NotClientAmount()
    {
        var payment = PendingPayment();
        payment.Amount = 222.50m;
        var shift = DraftShift();
        SetupOwnedPayment(payment, shift);
        _attempts
            .Setup(a => a.GetByIdempotencyKeyAsync(IdempotencyKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync((PaymentAttempt?)null);
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<PaymentAttempt>());
        _attempts
            .Setup(a => a.AddAsync(It.IsAny<PaymentAttempt>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Callback<PaymentAttempt, CancellationToken>((attempt, _) => attempt.Id = 1);
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());
        ProviderOrderCreateRequest? captured = null;
        _provider
            .Setup(p => p.CreateOrderAsync(It.IsAny<ProviderOrderCreateRequest>(), It.IsAny<CancellationToken>()))
            .Callback<ProviderOrderCreateRequest, CancellationToken>((request, _) => captured = request)
            .ReturnsAsync(
                new ProviderOrderCreateResult
                {
                    Succeeded = true,
                    ProviderOrderId = "order_amt",
                    AmountSubunits = 22250,
                    Currency = "INR",
                }
            );

        var result = await _sut.StartCheckoutAsync(EmployerUserId, PaymentId, IdempotencyKey);

        Assert.True(result.Succeeded);
        Assert.NotNull(captured);
        Assert.Equal(22250, captured!.AmountSubunits);
        Assert.Equal(222.50m, result.Data!.Amount);
    }

    [Fact]
    public async Task Verify_ValidCaptured_FundsPayment()
    {
        var payment = AwaitingPayment();
        var attempt = PendingAttempt("order_1");
        SetupOwnedPayment(payment, DraftShift());
        SetupTrackedAttempt(attempt);
        _provider
            .Setup(p =>
                p.VerifyCheckoutSignature("order_1", "pay_1", "sig_ok", attempt.Id)
            )
            .Returns(true);
        _provider
            .Setup(p => p.FetchPaymentAsync("pay_1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new ProviderPaymentDetails
                {
                    ProviderPaymentId = "pay_1",
                    ProviderOrderId = "order_1",
                    AmountSubunits = 15000,
                    Currency = "INR",
                    Status = "captured",
                    Captured = true,
                }
            );
        _attempts
            .Setup(a =>
                a.GetByProviderPaymentIdAsync("Razorpay", "pay_1", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((PaymentAttempt?)null);
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());

        var result = await _sut.VerifyPaymentAsync(
            EmployerUserId,
            PaymentId,
            new VerifyPaymentRequest
            {
                RazorpayOrderId = "order_1",
                RazorpayPaymentId = "pay_1",
                RazorpaySignature = "sig_ok",
            }
        );

        Assert.True(result.Succeeded);
        Assert.Equal(PaymentStatus.Funded, payment.Status);
        Assert.NotNull(payment.PaidAt);
        Assert.Equal(PaymentAttemptStatus.Succeeded, attempt.Status);
        Assert.Equal("pay_1", attempt.ProviderPaymentId);
        _attempts.Verify(
            a => a.UpdateAsync(It.IsAny<PaymentAttempt>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Verify_InvalidSignature_Rejected()
    {
        var payment = AwaitingPayment();
        var attempt = PendingAttempt("order_1");
        SetupOwnedPayment(payment, DraftShift());
        SetupTrackedAttempt(attempt);
        _provider
            .Setup(p =>
                p.VerifyCheckoutSignature("order_1", "pay_1", "bad", attempt.Id)
            )
            .Returns(false);

        var result = await _sut.VerifyPaymentAsync(
            EmployerUserId,
            PaymentId,
            new VerifyPaymentRequest
            {
                RazorpayOrderId = "order_1",
                RazorpayPaymentId = "pay_1",
                RazorpaySignature = "bad",
            }
        );

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentStatus.AwaitingProviderConfirmation, payment.Status);
        Assert.Contains("signature", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Verify_WrongOrderId_Rejected()
    {
        var payment = AwaitingPayment();
        SetupOwnedPayment(payment, DraftShift());
        _attempts
            .Setup(a =>
                a.GetTrackedByPaymentIdAndProviderOrderIdAsync(
                    PaymentId,
                    "order_wrong",
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((PaymentAttempt?)null);

        var result = await _sut.VerifyPaymentAsync(
            EmployerUserId,
            PaymentId,
            new VerifyPaymentRequest
            {
                RazorpayOrderId = "order_wrong",
                RazorpayPaymentId = "pay_1",
                RazorpaySignature = "sig",
            }
        );

        Assert.False(result.Succeeded);
        Assert.Contains("order", result.Error, StringComparison.OrdinalIgnoreCase);
        _provider.Verify(
            p =>
                p.VerifyCheckoutSignature(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<int?>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task Verify_WrongProviderPaymentOrderAssociation_Rejected()
    {
        var payment = AwaitingPayment();
        var attempt = PendingAttempt("order_1");
        SetupOwnedPayment(payment, DraftShift());
        SetupTrackedAttempt(attempt);
        SetupValidSignature(attempt, "sig");
        _provider
            .Setup(p => p.FetchPaymentAsync("pay_1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new ProviderPaymentDetails
                {
                    ProviderPaymentId = "pay_1",
                    ProviderOrderId = "order_other",
                    AmountSubunits = 15000,
                    Currency = "INR",
                    Status = "captured",
                    Captured = true,
                }
            );

        var result = await _sut.VerifyPaymentAsync(
            EmployerUserId,
            PaymentId,
            new VerifyPaymentRequest
            {
                RazorpayOrderId = "order_1",
                RazorpayPaymentId = "pay_1",
                RazorpaySignature = "sig",
            }
        );

        Assert.False(result.Succeeded);
        Assert.Contains("order", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(PaymentStatus.AwaitingProviderConfirmation, payment.Status);
    }

    [Fact]
    public async Task Verify_WrongAmount_Rejected()
    {
        var payment = AwaitingPayment();
        var attempt = PendingAttempt("order_1");
        SetupOwnedPayment(payment, DraftShift());
        SetupTrackedAttempt(attempt);
        SetupValidSignature(attempt, "sig");
        _provider
            .Setup(p => p.FetchPaymentAsync("pay_1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new ProviderPaymentDetails
                {
                    ProviderPaymentId = "pay_1",
                    ProviderOrderId = "order_1",
                    AmountSubunits = 999,
                    Currency = "INR",
                    Status = "captured",
                    Captured = true,
                }
            );

        var result = await _sut.VerifyPaymentAsync(
            EmployerUserId,
            PaymentId,
            new VerifyPaymentRequest
            {
                RazorpayOrderId = "order_1",
                RazorpayPaymentId = "pay_1",
                RazorpaySignature = "sig",
            }
        );

        Assert.False(result.Succeeded);
        Assert.Contains("amount", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Verify_WrongCurrency_Rejected()
    {
        var payment = AwaitingPayment();
        var attempt = PendingAttempt("order_1");
        SetupOwnedPayment(payment, DraftShift());
        SetupTrackedAttempt(attempt);
        SetupValidSignature(attempt, "sig");
        _provider
            .Setup(p => p.FetchPaymentAsync("pay_1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new ProviderPaymentDetails
                {
                    ProviderPaymentId = "pay_1",
                    ProviderOrderId = "order_1",
                    AmountSubunits = 15000,
                    Currency = "USD",
                    Status = "captured",
                    Captured = true,
                }
            );

        var result = await _sut.VerifyPaymentAsync(
            EmployerUserId,
            PaymentId,
            new VerifyPaymentRequest
            {
                RazorpayOrderId = "order_1",
                RazorpayPaymentId = "pay_1",
                RazorpaySignature = "sig",
            }
        );

        Assert.False(result.Succeeded);
        Assert.Contains("currency", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Verify_OtherEmployer_ReturnsMissing()
    {
        var payment = AwaitingPayment();
        payment.EmployerUserId = OtherEmployerUserId;
        _payments
            .Setup(p => p.GetByIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);

        var result = await _sut.VerifyPaymentAsync(
            EmployerUserId,
            PaymentId,
            new VerifyPaymentRequest
            {
                RazorpayOrderId = "order_1",
                RazorpayPaymentId = "pay_1",
                RazorpaySignature = "sig",
            }
        );

        Assert.True(result.NotFound);
    }

    [Fact]
    public async Task Verify_DuplicateSameProviderPayment_IsIdempotent()
    {
        var payment = PendingPayment();
        payment.Status = PaymentStatus.Funded;
        payment.PaidAt = DateTime.UtcNow;
        SetupOwnedPayment(payment, DraftShift());
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new[]
                {
                    new PaymentAttempt
                    {
                        Id = 7,
                        PaymentId = PaymentId,
                        AttemptNumber = 1,
                        ProviderOrderId = "order_1",
                        ProviderPaymentId = "pay_1",
                        Status = PaymentAttemptStatus.Succeeded,
                        Provider = "Razorpay",
                        IdempotencyKey = IdempotencyKey,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                    },
                }
            );

        var result = await _sut.VerifyPaymentAsync(
            EmployerUserId,
            PaymentId,
            new VerifyPaymentRequest
            {
                RazorpayOrderId = "order_1",
                RazorpayPaymentId = "pay_1",
                RazorpaySignature = "sig",
            }
        );

        Assert.True(result.Succeeded);
        Assert.Equal(PaymentStatus.Funded, result.Data!.Status);
        _provider.Verify(
            p => p.FetchPaymentAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Verify_AlreadyFundedDifferentProviderPayment_Rejected()
    {
        var payment = PendingPayment();
        payment.Status = PaymentStatus.Funded;
        payment.PaidAt = DateTime.UtcNow;
        SetupOwnedPayment(payment, DraftShift());
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new[]
                {
                    new PaymentAttempt
                    {
                        Id = 7,
                        PaymentId = PaymentId,
                        AttemptNumber = 1,
                        ProviderOrderId = "order_1",
                        ProviderPaymentId = "pay_original",
                        Status = PaymentAttemptStatus.Succeeded,
                        Provider = "Razorpay",
                        IdempotencyKey = IdempotencyKey,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                    },
                }
            );

        var result = await _sut.VerifyPaymentAsync(
            EmployerUserId,
            PaymentId,
            new VerifyPaymentRequest
            {
                RazorpayOrderId = "order_1",
                RazorpayPaymentId = "pay_other",
                RazorpaySignature = "sig",
            }
        );

        Assert.True(result.Conflict);
        Assert.Contains("different provider payment", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Verify_AuthorizedButNotCaptured_NotFunded()
    {
        var payment = AwaitingPayment();
        var attempt = PendingAttempt("order_1");
        SetupOwnedPayment(payment, DraftShift());
        SetupTrackedAttempt(attempt);
        SetupValidSignature(attempt, "sig");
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

        var result = await _sut.VerifyPaymentAsync(
            EmployerUserId,
            PaymentId,
            new VerifyPaymentRequest
            {
                RazorpayOrderId = "order_1",
                RazorpayPaymentId = "pay_1",
                RazorpaySignature = "sig",
            }
        );

        Assert.False(result.Succeeded);
        Assert.Contains("not captured", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(PaymentStatus.AwaitingProviderConfirmation, payment.Status);
    }

    [Fact]
    public async Task Verify_ProviderUnavailable_NotFunded()
    {
        var payment = AwaitingPayment();
        var attempt = PendingAttempt("order_1");
        SetupOwnedPayment(payment, DraftShift());
        SetupTrackedAttempt(attempt);
        SetupValidSignature(attempt, "sig");
        _provider
            .Setup(p => p.FetchPaymentAsync("pay_1", It.IsAny<CancellationToken>()))
            .ReturnsAsync((ProviderPaymentDetails?)null);

        var result = await _sut.VerifyPaymentAsync(
            EmployerUserId,
            PaymentId,
            new VerifyPaymentRequest
            {
                RazorpayOrderId = "order_1",
                RazorpayPaymentId = "pay_1",
                RazorpaySignature = "sig",
            }
        );

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentStatus.AwaitingProviderConfirmation, payment.Status);
        Assert.Null(payment.PaidAt);
    }

    [Fact]
    public async Task Verify_ConcurrencyConflict_DoesNotOverwrite()
    {
        var payment = AwaitingPayment();
        var persistedSnapshot = AwaitingPayment();
        var attempt = PendingAttempt("order_1");
        SetupOwnedPayment(payment, DraftShift());
        // After failed save, confirmation reloads a DB snapshot (not the dirty tracked instance).
        _payments
            .SetupSequence(p => p.GetByIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment)
            .ReturnsAsync(payment)
            .ReturnsAsync(persistedSnapshot);
        SetupTrackedAttempt(attempt);
        SetupValidSignature(attempt, "sig");
        _provider
            .Setup(p => p.FetchPaymentAsync("pay_1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new ProviderPaymentDetails
                {
                    ProviderPaymentId = "pay_1",
                    ProviderOrderId = "order_1",
                    AmountSubunits = 15000,
                    Currency = "INR",
                    Status = "captured",
                    Captured = true,
                }
            );
        _attempts
            .Setup(a =>
                a.GetByProviderPaymentIdAsync("Razorpay", "pay_1", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((PaymentAttempt?)null);
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<PaymentAttempt>());
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                PaymentSaveResult.ConcurrencyConflict(new InvalidOperationException("rowversion"))
            );

        var result = await _sut.VerifyPaymentAsync(
            EmployerUserId,
            PaymentId,
            new VerifyPaymentRequest
            {
                RazorpayOrderId = "order_1",
                RazorpayPaymentId = "pay_1",
                RazorpaySignature = "sig",
            }
        );

        Assert.False(result.Succeeded);
        Assert.Contains("modified by another request", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(PaymentStatus.Pending)]
    [InlineData(PaymentStatus.Cancelled)]
    [InlineData(PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Refunded)]
    [InlineData(PaymentStatus.PartiallyRefunded)]
    public async Task Verify_UnexpectedPaymentStatus_Rejected(PaymentStatus status)
    {
        var payment = PendingPayment();
        payment.Status = status;
        payment.PaidAt = null;
        SetupOwnedPayment(payment, DraftShift());

        var result = await _sut.VerifyPaymentAsync(
            EmployerUserId,
            PaymentId,
            new VerifyPaymentRequest
            {
                RazorpayOrderId = "order_1",
                RazorpayPaymentId = "pay_1",
                RazorpaySignature = "sig",
            }
        );

        Assert.False(result.Succeeded);
        Assert.False(result.Conflict);
        Assert.Contains("AwaitingProviderConfirmation", result.Error);
        _attempts.Verify(
            a =>
                a.GetTrackedByPaymentIdAndProviderOrderIdAsync(
                    It.IsAny<int>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
        _provider.Verify(
            p => p.FetchPaymentAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Verify_TrackedAttemptMutationsPersistWithoutUpdateAsync()
    {
        var payment = AwaitingPayment();
        var attempt = PendingAttempt("order_1");
        SetupOwnedPayment(payment, DraftShift());
        SetupTrackedAttempt(attempt);
        SetupValidSignature(attempt, "sig_ok");
        _provider
            .Setup(p => p.FetchPaymentAsync("pay_1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new ProviderPaymentDetails
                {
                    ProviderPaymentId = "pay_1",
                    ProviderOrderId = "order_1",
                    AmountSubunits = 15000,
                    Currency = "INR",
                    Status = "captured",
                    Captured = true,
                }
            );
        _attempts
            .Setup(a =>
                a.GetByProviderPaymentIdAsync("Razorpay", "pay_1", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((PaymentAttempt?)null);
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());

        var result = await _sut.VerifyPaymentAsync(
            EmployerUserId,
            PaymentId,
            new VerifyPaymentRequest
            {
                RazorpayOrderId = "order_1",
                RazorpayPaymentId = "pay_1",
                RazorpaySignature = "sig_ok",
            }
        );

        Assert.True(result.Succeeded);
        Assert.Equal(PaymentAttemptStatus.Succeeded, attempt.Status);
        Assert.Equal("pay_1", attempt.ProviderPaymentId);
        _attempts.Verify(
            a =>
                a.GetTrackedByPaymentIdAndProviderOrderIdAsync(
                    PaymentId,
                    "order_1",
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        _attempts.Verify(
            a => a.UpdateAsync(It.IsAny<PaymentAttempt>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    private void SetupTrackedAttempt(PaymentAttempt attempt)
    {
        _attempts
            .Setup(a =>
                a.GetTrackedByPaymentIdAndProviderOrderIdAsync(
                    PaymentId,
                    attempt.ProviderOrderId!,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(attempt);
        _attempts
            .Setup(a => a.GetByIdAsync(attempt.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(attempt);
    }

    private void SetupValidSignature(PaymentAttempt attempt, string signature)
    {
        _provider
            .Setup(p =>
                p.VerifyCheckoutSignature(
                    attempt.ProviderOrderId!,
                    "pay_1",
                    signature,
                    attempt.Id
                )
            )
            .Returns(true);
    }

    private void SetupOwnedPayment(Payment payment, Shift shift)
    {
        _payments
            .Setup(p => p.GetByIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);
        _shifts
            .Setup(s => s.FindForEmployerAsync(ShiftId, EmployerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(shift);
    }

    private static Shift DraftShift()
    {
        var start = new DateTime(2026, 11, 13, 10, 0, 0, DateTimeKind.Utc);
        return new Shift
        {
            Id = ShiftId,
            EmployerUserId = EmployerUserId,
            StudentsNeeded = 3,
            HourlyRateId = 5,
            StartsAt = start,
            EndsAt = start.AddHours(1.5),
            Status = ShiftStatus.Draft,
            FloorStation = "A1",
        };
    }

    private static Payment PendingPayment() =>
        new()
        {
            Id = PaymentId,
            ShiftId = ShiftId,
            EmployerUserId = EmployerUserId,
            SlotNumber = 1,
            Amount = 150m,
            Currency = "INR",
            Provider = "Razorpay",
            Status = PaymentStatus.Pending,
            CreatedAt = DateTime.UtcNow.AddHours(-1),
            UpdatedAt = DateTime.UtcNow.AddHours(-1),
        };

    private static Payment AwaitingPayment()
    {
        var payment = PendingPayment();
        payment.Status = PaymentStatus.AwaitingProviderConfirmation;
        return payment;
    }

    private static PaymentAttempt PendingAttempt(string orderId) =>
        new()
        {
            Id = 77,
            PaymentId = PaymentId,
            AttemptNumber = 1,
            Provider = "Razorpay",
            IdempotencyKey = IdempotencyKey,
            ProviderOrderId = orderId,
            Status = PaymentAttemptStatus.Pending,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
}
