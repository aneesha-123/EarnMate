using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Options;
using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace EarnMate.Application.Tests.Payments;

public class TransferServiceTests
{
    private const int PaymentId = 45;
    private const int StudentUserId = 20;
    private const int EmployerUserId = 10;
    private const int ApplicationId = 77;
    private const int AccountId = 5;

    private readonly Mock<IPaymentRepository> _payments = new();
    private readonly Mock<IPaymentAttemptRepository> _attempts = new();
    private readonly Mock<IRefundRepository> _refunds = new();
    private readonly Mock<ITransferRepository> _transfers = new();
    private readonly Mock<IStudentPaymentAccountRepository> _accounts = new();
    private readonly Mock<IPayoutFactsReader> _facts = new();
    private readonly Mock<IPaymentProvider> _provider = new();
    private readonly Mock<IAppDbTransaction> _transactions = new();
    private TransfersOptions _options = new() { Enabled = false };

    private TransferService CreateSut(bool transfersEnabled = false)
    {
        _options = new TransfersOptions { Enabled = transfersEnabled };
        _provider.SetupGet(p => p.ProviderName).Returns("Razorpay");
        _transactions
            .Setup(t =>
                t.ExecuteSerializableAsync(
                    It.IsAny<Func<CancellationToken, Task<Transfer?>>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns<Func<CancellationToken, Task<Transfer?>>, CancellationToken>((op, ct) => op(ct));
        _transactions
            .Setup(t =>
                t.ExecuteSerializableAsync(
                    It.IsAny<Func<CancellationToken, Task<bool>>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns<Func<CancellationToken, Task<bool>>, CancellationToken>((op, ct) => op(ct));
        _payments
            .Setup(p => p.TrySaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentSaveResult.Succeeded());
        _transfers
            .Setup(t => t.AddAsync(It.IsAny<Transfer>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Callback<Transfer, CancellationToken>((transfer, _) => transfer.Id = 99);
        _transfers
            .Setup(t => t.UpdateAsync(It.IsAny<Transfer>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        return new TransferService(
            _payments.Object,
            _attempts.Object,
            _refunds.Object,
            _transfers.Object,
            _accounts.Object,
            _facts.Object,
            _provider.Object,
            _transactions.Object,
            Microsoft.Extensions.Options.Options.Create(_options),
            NullLogger<TransferService>.Instance
        );
    }

    [Fact]
    public async Task Eligible_WhenFundedHiredCheckedOut_AndAccountActive()
    {
        var sut = CreateSut();
        SetupEligiblePayment();
        SetupEmptyFunds();

        var result = await sut.CheckEligibilityAsync(PaymentId, StudentUserId, null, false);

        Assert.True(result.IsEligible);
        Assert.Equal(1000m, result.RemainingPayoutAmount);
        Assert.Empty(result.BlockingReasons);
    }

    [Theory]
    [InlineData(PaymentStatus.Pending)]
    [InlineData(PaymentStatus.AwaitingProviderConfirmation)]
    [InlineData(PaymentStatus.Cancelled)]
    public async Task Ineligible_ForNonFundedStatuses(PaymentStatus status)
    {
        var sut = CreateSut();
        SetupPayment(status, paidAt: DateTime.UtcNow);
        SetupEmptyFunds();

        var result = await sut.CheckEligibilityAsync(PaymentId, StudentUserId, null, false);

        Assert.False(result.IsEligible);
        Assert.Contains(result.BlockingReasons, r => r.Contains("payout-eligible", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Ineligible_WithoutPaidAt()
    {
        var sut = CreateSut();
        SetupPayment(PaymentStatus.Funded, paidAt: null);
        SetupEmptyFunds();

        var result = await sut.CheckEligibilityAsync(PaymentId, StudentUserId, null, false);

        Assert.False(result.IsEligible);
        Assert.Contains(result.BlockingReasons, r => r.Contains("PaidAt", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Ineligible_WithoutStudentOrApplication()
    {
        var sut = CreateSut();
        var payment = FundedPayment();
        payment.StudentUserId = null;
        payment.ApplicationId = null;
        SetupPaymentEntity(payment);
        SetupEmptyFunds();

        var result = await sut.CheckEligibilityAsync(PaymentId, null, EmployerUserId, false);

        Assert.False(result.IsEligible);
        Assert.Contains(result.BlockingReasons, r => r.Contains("allocated", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task WrongStudent_CannotViewEligibility()
    {
        var sut = CreateSut();
        SetupEligiblePayment();
        SetupEmptyFunds();

        var result = await sut.CheckEligibilityAsync(PaymentId, 999, null, false);

        Assert.False(result.IsEligible);
        Assert.Equal("Payment was not found.", result.BlockingReasons.Single());
    }

    [Fact]
    public async Task InactiveAccount_IsIneligible()
    {
        var sut = CreateSut();
        SetupEligiblePayment(accountStatus: StudentPaymentAccountStatus.Inactive);
        SetupEmptyFunds();

        var result = await sut.CheckEligibilityAsync(PaymentId, StudentUserId, null, false);

        Assert.False(result.IsEligible);
        Assert.Contains(result.BlockingReasons, r => r.Contains("Active", StringComparison.Ordinal));
    }

    [Fact]
    public async Task MissingAccount_IsIneligible()
    {
        var sut = CreateSut();
        SetupEligiblePayment(includeAccount: false);
        SetupEmptyFunds();

        var result = await sut.CheckEligibilityAsync(PaymentId, StudentUserId, null, false);

        Assert.False(result.IsEligible);
        Assert.Contains(result.BlockingReasons, r => r.Contains("payout account", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task WorkNotCompleted_IsIneligible()
    {
        var sut = CreateSut();
        SetupEligiblePayment(checkedOut: false);
        SetupEmptyFunds();

        var result = await sut.CheckEligibilityAsync(PaymentId, StudentUserId, null, false);

        Assert.False(result.IsEligible);
        Assert.Contains(result.BlockingReasons, r => r.Contains("not completed", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task MissingAttendance_IsIneligible()
    {
        var sut = CreateSut();
        SetupEligiblePayment(includeAttendance: false);
        SetupEmptyFunds();

        var result = await sut.CheckEligibilityAsync(PaymentId, StudentUserId, null, false);

        Assert.False(result.IsEligible);
        Assert.Contains(result.BlockingReasons, r => r.Contains("missing", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task PendingRefund_ReducesAvailablePayout()
    {
        Assert.Equal(
            500m,
            PaymentFundsRules.RemainingAvailable(
                1000m,
                new[] { new Refund { Amount = 200m, Status = RefundStatus.Processed }, new Refund { Amount = 300m, Status = RefundStatus.Pending } },
                Array.Empty<Transfer>()
            )
        );
    }

    [Fact]
    public async Task PendingTransfer_ReservesAmount()
    {
        Assert.Equal(
            400m,
            PaymentFundsRules.RemainingAvailable(
                1000m,
                Array.Empty<Refund>(),
                new[] { new Transfer { Amount = 600m, TransferStatus = TransferStatus.Created } }
            )
        );
        await Task.CompletedTask;
    }

    [Fact]
    public void FailedTransfer_ReleasesReservation()
    {
        Assert.Equal(
            1000m,
            PaymentFundsRules.RemainingAvailable(
                1000m,
                Array.Empty<Refund>(),
                new[] { new Transfer { Amount = 600m, TransferStatus = TransferStatus.Failed } }
            )
        );
    }

    [Fact]
    public void UncertainTransfer_RemainsReserved()
    {
        Assert.Equal(
            0m,
            PaymentFundsRules.RemainingAvailable(
                1000m,
                Array.Empty<Refund>(),
                new[] { new Transfer { Amount = 1000m, TransferStatus = TransferStatus.Created } }
            )
        );
    }

    [Fact]
    public void SuccessfulTransfer_ConsumesAmount()
    {
        Assert.Equal(
            250m,
            PaymentFundsRules.RemainingAvailable(
                1000m,
                Array.Empty<Refund>(),
                new[] { new Transfer { Amount = 750m, TransferStatus = TransferStatus.Succeeded } }
            )
        );
    }

    [Fact]
    public void RefundCannotExceedAfterSuccessfulTransfer()
    {
        Assert.Equal(
            200m,
            PaymentFundsRules.RemainingAvailable(
                1000m,
                Array.Empty<Refund>(),
                new[] { new Transfer { Amount = 800m, TransferStatus = TransferStatus.Succeeded } }
            )
        );
    }

    [Fact]
    public void RefundCannotConsumePendingTransferReservation()
    {
        Assert.Equal(
            0m,
            PaymentFundsRules.RemainingAvailable(
                1000m,
                Array.Empty<Refund>(),
                new[] { new Transfer { Amount = 1000m, TransferStatus = TransferStatus.Processing } }
            )
        );
    }

    [Fact]
    public void TransferCannotConsumePendingRefundReservation()
    {
        Assert.Equal(
            0m,
            PaymentFundsRules.RemainingAvailable(
                1000m,
                new[] { new Refund { Amount = 1000m, Status = RefundStatus.Created } },
                Array.Empty<Transfer>()
            )
        );
    }

    [Fact]
    public async Task Create_WhenTransfersDisabled_DoesNotPersistOrCallProvider()
    {
        var sut = CreateSut(transfersEnabled: false);
        SetupEligiblePayment();
        SetupEmptyFunds();

        var result = await sut.CreateAsync(PaymentId, "transfer-key-001", isAdmin: true);

        Assert.True(result.FeatureDisabled);
        _transfers.Verify(
            t => t.AddAsync(It.IsAny<Transfer>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        _provider.Verify(
            p => p.CreateTransferAsync(It.IsAny<ProviderTransferCreateRequest>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Create_NonAdmin_IsRejectedWithoutCallingProvider()
    {
        var sut = CreateSut(transfersEnabled: true);
        var result = await sut.CreateAsync(PaymentId, "transfer-key-admin-only", isAdmin: false);
        Assert.False(result.Succeeded);
        Assert.Contains("administrative", result.Error!, StringComparison.OrdinalIgnoreCase);
        _provider.Verify(
            p => p.CreateTransferAsync(It.IsAny<ProviderTransferCreateRequest>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task CreateForEmployer_WhenDisabled_Returns503Path()
    {
        var sut = CreateSut(transfersEnabled: false);
        SetupEligiblePayment();
        SetupEmptyFunds();

        var result = await sut.CreateForEmployerAsync(
            EmployerUserId,
            PaymentId,
            "emp-transfer-key-001"
        );

        Assert.True(result.FeatureDisabled);
        _provider.Verify(
            p => p.CreateTransferAsync(It.IsAny<ProviderTransferCreateRequest>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task CreateForEmployer_WrongEmployer_ReturnsNotFound()
    {
        var sut = CreateSut(transfersEnabled: true);
        SetupEligiblePayment();
        SetupEmptyFunds();

        var result = await sut.CreateForEmployerAsync(
            employerUserId: 999,
            PaymentId,
            "emp-transfer-key-002"
        );

        Assert.True(result.NotFound);
        _provider.Verify(
            p => p.CreateTransferAsync(It.IsAny<ProviderTransferCreateRequest>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task CreateForEmployer_SameIdempotencyKey_IsIdempotent()
    {
        var sut = CreateSut(transfersEnabled: true);
        SetupEligiblePayment();
        SetupEmptyFunds();
        var existing = new Transfer
        {
            Id = 22,
            PaymentId = PaymentId,
            AttemptNumber = 1,
            Amount = 1000m,
            Currency = "INR",
            TransferStatus = TransferStatus.Initiated,
            SettlementStatus = SettlementStatus.NotStarted,
            IdempotencyKey = "emp-transfer-key-003",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
        };
        _transfers
            .Setup(t => t.GetByIdempotencyKeyAsync("emp-transfer-key-003", It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        var result = await sut.CreateForEmployerAsync(
            EmployerUserId,
            PaymentId,
            "emp-transfer-key-003"
        );

        Assert.True(result.Succeeded);
        Assert.Equal(22, result.Data!.TransferId);
        Assert.Equal("Initiated", result.Data.TransferStatus);
        Assert.Equal("NotStarted", result.Data.SettlementStatus);
        _provider.Verify(
            p => p.CreateTransferAsync(It.IsAny<ProviderTransferCreateRequest>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Create_WhenEnabled_IsIdempotentForSameKey()
    {
        var sut = CreateSut(transfersEnabled: true);
        var existing = new Transfer
        {
            Id = 11,
            PaymentId = PaymentId,
            AttemptNumber = 1,
            Amount = 1000m,
            Currency = "INR",
            TransferStatus = TransferStatus.Created,
            SettlementStatus = SettlementStatus.NotStarted,
            IdempotencyKey = "transfer-key-001",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
        };
        _transfers
            .Setup(t => t.GetByIdempotencyKeyAsync("transfer-key-001", It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        var result = await sut.CreateAsync(PaymentId, "transfer-key-001", isAdmin: true);

        Assert.True(result.Succeeded);
        Assert.Equal(11, result.Data!.TransferId);
        _provider.Verify(
            p => p.CreateTransferAsync(It.IsAny<ProviderTransferCreateRequest>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Retry_AfterUncertain_IsBlocked()
    {
        var sut = CreateSut(transfersEnabled: true);
        _transfers
            .Setup(t => t.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new List<Transfer>
                {
                    new()
                    {
                        Id = 1,
                        PaymentId = PaymentId,
                        AttemptNumber = 1,
                        Amount = 1000m,
                        Currency = "INR",
                        TransferStatus = TransferStatus.Created,
                        SettlementStatus = SettlementStatus.NotStarted,
                        IdempotencyKey = "old",
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                        RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
                    },
                }
            );

        var result = await sut.RetryFailedAsync(PaymentId, "transfer-retry-001", isAdmin: true);

        Assert.True(result.Conflict);
        Assert.Contains("uncertain", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Retry_AfterConfirmedFailure_CreatesNewAttempt_WhenEnabled()
    {
        var sut = CreateSut(transfersEnabled: true);
        SetupEligiblePayment();
        var failed = new Transfer
        {
            Id = 1,
            PaymentId = PaymentId,
            AttemptNumber = 1,
            Amount = 1000m,
            Currency = "INR",
            TransferStatus = TransferStatus.Failed,
            SettlementStatus = SettlementStatus.Failed,
            IdempotencyKey = "old",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
        };
        _transfers
            .Setup(t => t.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Transfer> { failed });
        _transfers
            .Setup(t => t.ListByPaymentIdForUpdateAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Transfer> { failed });
        _transfers
            .Setup(t => t.GetByIdempotencyKeyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Transfer?)null);
        _transfers
            .Setup(t => t.GetTrackedByIdempotencyKeyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Transfer?)null);
        _transfers
            .Setup(t => t.GetMaxAttemptNumberAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        _refunds
            .Setup(r => r.ListByPaymentIdForUpdateAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Refund>());
        _provider
            .Setup(p =>
                p.CreateTransferAsync(It.IsAny<ProviderTransferCreateRequest>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                new ProviderTransferCreateResult
                {
                    Succeeded = true,
                    ProviderTransferId = "trf_1",
                    ProviderTransferStatus = "processed",
                    ProviderSettlementStatus = "pending",
                }
            );
        Transfer? reserved = null;
        _transfers
            .Setup(t => t.AddAsync(It.IsAny<Transfer>(), It.IsAny<CancellationToken>()))
            .Callback<Transfer, CancellationToken>(
                (transfer, _) =>
                {
                    transfer.Id = 2;
                    reserved = transfer;
                }
            )
            .Returns(Task.CompletedTask);
        _transfers
            .Setup(t => t.GetTrackedByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => reserved!);
        _transfers
            .Setup(t => t.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => reserved!);

        var result = await sut.RetryFailedAsync(PaymentId, "transfer-retry-002", isAdmin: true);

        Assert.True(result.Succeeded);
        Assert.Equal(2, reserved!.AttemptNumber);
    }

    [Fact]
    public async Task ProviderTimeout_DoesNotBlindDuplicate()
    {
        var sut = CreateSut(transfersEnabled: true);
        SetupEligiblePayment();
        SetupEmptyFunds();
        _transfers
            .Setup(t => t.GetByIdempotencyKeyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Transfer?)null);
        _transfers
            .Setup(t => t.GetTrackedByIdempotencyKeyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Transfer?)null);
        _transfers
            .Setup(t => t.GetMaxAttemptNumberAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);
        Transfer? reserved = null;
        _transfers
            .Setup(t => t.AddAsync(It.IsAny<Transfer>(), It.IsAny<CancellationToken>()))
            .Callback<Transfer, CancellationToken>(
                (transfer, _) =>
                {
                    transfer.Id = 3;
                    reserved = transfer;
                }
            )
            .Returns(Task.CompletedTask);
        _provider
            .Setup(p =>
                p.CreateTransferAsync(It.IsAny<ProviderTransferCreateRequest>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                new ProviderTransferCreateResult
                {
                    Succeeded = false,
                    IsAmbiguousFailure = true,
                    ErrorMessage = "timeout",
                }
            );

        var result = await sut.CreateAsync(PaymentId, "transfer-key-timeout", isAdmin: true);

        Assert.True(result.Conflict);
        Assert.Equal(TransferStatus.Created, reserved!.TransferStatus);
        _provider.Verify(
            p => p.CreateTransferAsync(It.IsAny<ProviderTransferCreateRequest>(), It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task StudentCannotReadAnotherStudentsTransfer()
    {
        var sut = CreateSut();
        _transfers
            .Setup(t => t.GetByIdAsync(9, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new Transfer
                {
                    Id = 9,
                    PaymentId = PaymentId,
                    StudentPaymentAccountId = AccountId,
                    Amount = 100m,
                    Currency = "INR",
                    TransferStatus = TransferStatus.Succeeded,
                    SettlementStatus = SettlementStatus.Settled,
                    IdempotencyKey = "k",
                    AttemptNumber = 1,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                    RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
                }
            );
        _accounts
            .Setup(a => a.GetByIdAsync(AccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new StudentPaymentAccount
                {
                    Id = AccountId,
                    StudentUserId = 999,
                    Provider = "Razorpay",
                    ProviderAccountId = "acc_x",
                    AccountStatus = StudentPaymentAccountStatus.Active,
                    IsCurrent = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                    RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
                }
            );

        var result = await sut.GetForStudentAsync(StudentUserId, 9);

        Assert.Null(result);
    }

    [Fact]
    public async Task OnboardingDisabled_BlocksAccountActivation()
    {
        var route = new Mock<IRazorpayRouteAccountClient>();
        route.SetupGet(r => r.IsConfigured).Returns(false);
        var accounts = new StudentPaymentAccountService(
            _accounts.Object,
            route.Object,
            _provider.Object,
            Microsoft.Extensions.Options.Options.Create(
                new EarnMate.Application.Options.RazorpayRouteOptions { Enabled = false }
            ),
            NullLogger<StudentPaymentAccountService>.Instance
        );
        _provider.SetupGet(p => p.ProviderName).Returns("Razorpay");

        var result = await accounts.StartOnboardingAsync(
            StudentUserId,
            new StudentPayoutOnboardingRequest
            {
                LegalName = "Ada Student",
                Email = "ada@example.com",
                Phone = "9876543210",
                SettlementMethod = "bank_account",
                BankAccountNumber = "123456789012",
                BankIfsc = "HDFC0000317",
                TncAccepted = true,
                ConfirmSubmission = true,
            }
        );

        Assert.True(result.FeatureDisabled);
    }

    [Fact]
    public async Task Webhook_DuplicateProcessed_DoesNotDowngrade()
    {
        var sut = CreateSut();
        var transfer = new Transfer
        {
            Id = 8,
            PaymentId = PaymentId,
            ProviderTransferId = "trf_x",
            TransferStatus = TransferStatus.Succeeded,
            SettlementStatus = SettlementStatus.Settled,
            Amount = 100m,
            Currency = "INR",
            IdempotencyKey = "k",
            AttemptNumber = 1,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
        };
        _transfers
            .Setup(t =>
                t.GetByProviderTransferIdAsync("Razorpay", "trf_x", It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(transfer);
        _transfers
            .Setup(t => t.GetTrackedByIdAsync(8, It.IsAny<CancellationToken>()))
            .ReturnsAsync(transfer);

        var result = await sut.ApplyProviderTransferEventAsync("trf_x", "transfer.failed");

        Assert.Equal(WebhookEventHandleOutcome.IgnoredNonFunding, result.Outcome);
    }

    private void SetupEligiblePayment(
        StudentPaymentAccountStatus accountStatus = StudentPaymentAccountStatus.Active,
        bool includeAccount = true,
        bool checkedOut = true,
        bool includeAttendance = true
    )
    {
        SetupPaymentEntity(FundedPayment(PaymentStatus.Funded, DateTime.UtcNow));
        // Reset attempts for eligible path (SetupPayment clears them).
        SetupSucceededAttempt();
        if (includeAccount)
        {
            _accounts
                .Setup(a =>
                    a.GetCurrentByStudentAndProviderAsync(
                        StudentUserId,
                        "Razorpay",
                        It.IsAny<CancellationToken>()
                    )
                )
                .ReturnsAsync(
                    new StudentPaymentAccount
                    {
                        Id = AccountId,
                        StudentUserId = StudentUserId,
                        Provider = "Razorpay",
                        ProviderAccountId = "acc_1",
                        AccountStatus = accountStatus,
                        IsCurrent = true,
                        ActivatedAt = DateTime.UtcNow,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                        RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
                    }
                );
            _accounts
                .Setup(a => a.GetByIdAsync(AccountId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(
                    new StudentPaymentAccount
                    {
                        Id = AccountId,
                        StudentUserId = StudentUserId,
                        Provider = "Razorpay",
                        ProviderAccountId = "acc_1",
                        AccountStatus = accountStatus,
                        IsCurrent = true,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                        RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
                    }
                );
        }
        else
        {
            _accounts
                .Setup(a =>
                    a.GetCurrentByStudentAndProviderAsync(
                        StudentUserId,
                        "Razorpay",
                        It.IsAny<CancellationToken>()
                    )
                )
                .ReturnsAsync((StudentPaymentAccount?)null);
        }

        _facts
            .Setup(f => f.GetApplicationFactsAsync(ApplicationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new PayoutApplicationFacts
                {
                    ApplicationId = ApplicationId,
                    ShiftId = 1,
                    StudentUserId = StudentUserId,
                    Status = 4,
                    HiredAt = DateTime.UtcNow,
                    ShiftExists = true,
                }
            );

        if (includeAttendance)
        {
            _facts
                .Setup(f =>
                    f.GetAttendanceByApplicationAsync(ApplicationId, It.IsAny<CancellationToken>())
                )
                .ReturnsAsync(
                    new PayoutAttendanceFacts
                    {
                        ApplicationId = ApplicationId,
                        CheckedInAt = DateTime.UtcNow.AddHours(-4),
                        CheckedOutAt = checkedOut ? DateTime.UtcNow : null,
                    }
                );
        }
        else
        {
            _facts
                .Setup(f =>
                    f.GetAttendanceByApplicationAsync(ApplicationId, It.IsAny<CancellationToken>())
                )
                .ReturnsAsync((PayoutAttendanceFacts?)null);
        }
    }

    private void SetupEmptyFunds()
    {
        _refunds
            .Setup(r => r.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Refund>());
        _refunds
            .Setup(r => r.ListByPaymentIdForUpdateAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Refund>());
        _transfers
            .Setup(t => t.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Transfer>());
        _transfers
            .Setup(t => t.ListByPaymentIdForUpdateAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Transfer>());
    }

    private void SetupPayment(PaymentStatus status, DateTime? paidAt)
    {
        SetupPaymentEntity(FundedPayment(status, paidAt));
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<PaymentAttempt>());
        SetupEmptyFunds();
    }

    private void SetupPaymentEntity(Payment payment)
    {
        _payments
            .Setup(p => p.GetByIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);
        _payments
            .Setup(p => p.GetByIdForUpdateAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);
    }

    private void SetupSucceededAttempt()
    {
        _attempts
            .Setup(a => a.ListByPaymentIdAsync(PaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new List<PaymentAttempt>
                {
                    new()
                    {
                        Id = 1,
                        PaymentId = PaymentId,
                        AttemptNumber = 1,
                        Provider = "Razorpay",
                        ProviderPaymentId = "pay_1",
                        ProviderOrderId = "order_1",
                        IdempotencyKey = "chk",
                        Status = PaymentAttemptStatus.Succeeded,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                        RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
                    },
                }
            );
    }

    private static Payment FundedPayment(
        PaymentStatus status = PaymentStatus.Funded,
        DateTime? paidAt = null
    ) =>
        new()
        {
            Id = PaymentId,
            ShiftId = 1,
            EmployerUserId = EmployerUserId,
            StudentUserId = StudentUserId,
            ApplicationId = ApplicationId,
            SlotNumber = 1,
            Amount = 1000m,
            Currency = "INR",
            Provider = "Razorpay",
            Status = status,
            PaidAt = paidAt,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
        };
}
