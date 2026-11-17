using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Options;
using EarnMate.Application.Payments;
using EarnMate.Application.Shifts;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Domain.Entities.Shift;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace EarnMate.Application.Tests.Payments;

/// <summary>
/// Cross-feature lifecycle scenarios A–E using fakes only (no live provider calls).
/// </summary>
public class PaymentLifecycleIntegrationTests
{
    private const int EmployerId = 10;
    private const int StudentId = 20;
    private const int ShiftId = 55;
    private const int ApplicationId = 77;

    [Fact]
    public void ScenarioA_PublishGate_RequiresAllSlotsFundedWithPaidAt()
    {
        var payments = new List<Payment>
        {
            Slot(1, PaymentStatus.Funded, DateTime.UtcNow),
            Slot(2, PaymentStatus.Pending, null),
        };

        Assert.Equal(new[] { 2 }, ShiftPublishFundingRules.FindUnfundedSlots(2, payments));

        payments[1].Status = PaymentStatus.Funded;
        payments[1].PaidAt = DateTime.UtcNow;
        Assert.Empty(ShiftPublishFundingRules.FindUnfundedSlots(2, payments));
    }

    [Fact]
    public void ScenarioA_HireAllocation_RequiresFundedPaidUnassignedSlot()
    {
        var eligible = Slot(1, PaymentStatus.Funded, DateTime.UtcNow);
        Assert.True(PaymentSlotAllocationRules.IsAvailableForAllocation(eligible, studentsNeeded: 3));

        var pending = Slot(2, PaymentStatus.Pending, null);
        Assert.False(PaymentSlotAllocationRules.IsAvailableForAllocation(pending, studentsNeeded: 3));

        var allocated = Slot(3, PaymentStatus.Funded, DateTime.UtcNow);
        allocated.StudentUserId = StudentId;
        allocated.ApplicationId = ApplicationId;
        Assert.False(PaymentSlotAllocationRules.IsAvailableForAllocation(allocated, studentsNeeded: 3));
    }

    [Fact]
    public void ScenarioB_HistoricalRefundsAffectAvailableFunds()
    {
        var refunds = new List<Refund>
        {
            new() { Amount = 300m, Status = RefundStatus.Pending, Currency = "INR" },
        };
        Assert.Equal(
            700m,
            PaymentFundsRules.RemainingAvailable(1000m, refunds, Array.Empty<Transfer>())
        );

        refunds[0].Status = RefundStatus.Processed;
        Assert.Equal(
            700m,
            PaymentFundsRules.RemainingAvailable(1000m, refunds, Array.Empty<Transfer>())
        );

        var failed = new List<Refund>
        {
            new() { Amount = 400m, Status = RefundStatus.Failed, Currency = "INR" },
        };
        Assert.Equal(
            1000m,
            PaymentFundsRules.RemainingAvailable(1000m, failed, Array.Empty<Transfer>())
        );
    }

    [Fact]
    public async Task ScenarioC_TransferDisabled_AndWorkCompletionRequired()
    {
        var transfers = CreateTransferService(enabled: false);
        SetupEligibleTransferMocks(transfers);

        var eligibility = await transfers.Service.CheckEligibilityAsync(
            45,
            StudentId,
            null,
            isAdmin: false
        );
        Assert.True(eligibility.IsEligible);
        Assert.False(eligibility.TransfersFeatureEnabled);

        var create = await transfers.Service.CreateAsync(45, "xfer-lifecycle-001", isAdmin: true);
        Assert.True(create.FeatureDisabled);

        transfers.Facts
            .Setup(f => f.GetAttendanceByApplicationAsync(ApplicationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new PayoutAttendanceFacts
                {
                    ApplicationId = ApplicationId,
                    CheckedInAt = DateTime.UtcNow,
                    CheckedOutAt = null,
                }
            );
        var blocked = await transfers.Service.CheckEligibilityAsync(45, StudentId, null, false);
        Assert.False(blocked.IsEligible);
        Assert.Contains(
            blocked.BlockingReasons,
            r => r.Contains("not completed", StringComparison.OrdinalIgnoreCase)
        );
    }

    [Fact]
    public void ScenarioC_SettlementSeparateFromTransferSuccess()
    {
        var transfer = new Transfer
        {
            Amount = 1000m,
            Currency = "INR",
            TransferStatus = TransferStatus.Succeeded,
            SettlementStatus = SettlementStatus.Pending,
        };
        Assert.Equal(TransferStatus.Succeeded, transfer.TransferStatus);
        Assert.NotEqual(SettlementStatus.Settled, transfer.SettlementStatus);
        Assert.Equal(
            0m,
            PaymentFundsRules.RemainingAvailable(
                1000m,
                Array.Empty<Refund>(),
                new[] { transfer }
            )
        );
    }

    [Fact]
    public void ScenarioD_RefundAndTransfer_CannotOverlapReservations()
    {
        var refunds = new[]
        {
            new Refund { Amount = 600m, Status = RefundStatus.Created, Currency = "INR" },
        };
        var transfers = new[]
        {
            new Transfer { Amount = 500m, TransferStatus = TransferStatus.Created, Currency = "INR" },
        };

        Assert.Equal(400m, PaymentFundsRules.RemainingAvailable(1000m, refunds, Array.Empty<Transfer>()));
        Assert.Equal(0m, PaymentFundsRules.RemainingAvailable(1000m, refunds, transfers));
        Assert.NotEmpty(PaymentFundsRules.ValidateInvariants(1000m, "INR", refunds, transfers));

        // Reverse: pending transfer blocks overlapping refund capacity.
        Assert.Equal(
            300m,
            PaymentFundsRules.RemainingAvailable(
                1000m,
                Array.Empty<Refund>(),
                new[] { new Transfer { Amount = 700m, TransferStatus = TransferStatus.Processing, Currency = "INR" } }
            )
        );
    }

    [Fact]
    public void ScenarioD_FailedOperations_ReleaseOnlyWhenConfirmedFailed()
    {
        Assert.Equal(
            0m,
            PaymentFundsRules.RemainingAvailable(
                1000m,
                Array.Empty<Refund>(),
                new[] { new Transfer { Amount = 1000m, TransferStatus = TransferStatus.Created, Currency = "INR" } }
            )
        );
        Assert.Equal(
            1000m,
            PaymentFundsRules.RemainingAvailable(
                1000m,
                Array.Empty<Refund>(),
                new[] { new Transfer { Amount = 1000m, TransferStatus = TransferStatus.Failed, Currency = "INR" } }
            )
        );
    }

    [Fact]
    public void ScenarioE_WebhookStateGuards()
    {
        Assert.False(
            TransferStatusRules.CanTransitionTransfer(TransferStatus.Succeeded, TransferStatus.Failed)
        );
        Assert.False(PaymentLifecycleStateRules.AllowsPaymentFailedMutation(PaymentStatus.Funded));
        Assert.True(
            PaymentLifecycleStateRules.CanTransitionPayment(
                PaymentStatus.AwaitingProviderConfirmation,
                PaymentStatus.Funded
            )
        );
    }

    [Fact]
    public async Task ScenarioE_UnknownEvent_AndRefundEventIgnored()
    {
        var transferSvc = new Mock<ITransferService>();
        var handler = new RazorpayWebhookEventHandler(
            new RazorpayWebhookPayloadParser(),
            new Mock<IPaymentAttemptRepository>().Object,
            new Mock<IPaymentRepository>().Object,
            new Mock<IPaymentConfirmationService>().Object,
            MockProvider().Object,
            transferSvc.Object,
            new Mock<IStudentPaymentAccountService>().Object,
            NullLogger<RazorpayWebhookEventHandler>.Instance
        );

        var unknown = await handler.HandleMinimizedPayloadAsync(
            """{"event":"invoice.paid","payment_id":null,"order_id":null,"entity_id":null,"refund_id":null,"transfer_id":null}"""
        );
        Assert.Equal(WebhookEventHandleOutcome.UnsupportedEvent, unknown.Outcome);

        var duplicate = await handler.HandleMinimizedPayloadAsync(
            """{"event":"refund.failed","payment_id":"pay_1","order_id":null,"entity_id":null,"refund_id":"rfnd_1","transfer_id":null}"""
        );
        Assert.Equal(WebhookEventHandleOutcome.IgnoredNonFunding, duplicate.Outcome);
        Assert.Equal("Refunds are disabled.", duplicate.Reason);
    }

    private static Payment Slot(int slot, PaymentStatus status, DateTime? paidAt) =>
        new()
        {
            Id = slot,
            ShiftId = ShiftId,
            EmployerUserId = EmployerId,
            SlotNumber = slot,
            Amount = 500m,
            Currency = "INR",
            Provider = "Razorpay",
            Status = status,
            PaidAt = paidAt,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
        };

    private static Mock<IPaymentProvider> MockProvider()
    {
        var mock = new Mock<IPaymentProvider>();
        mock.SetupGet(p => p.ProviderName).Returns("Razorpay");
        return mock;
    }

    private sealed record TransferHarness(
        TransferService Service,
        Mock<IPayoutFactsReader> Facts,
        Mock<IStudentPaymentAccountRepository> Accounts
    );

    private static TransferHarness CreateTransferService(bool enabled)
    {
        var payments = new Mock<IPaymentRepository>();
        var attempts = new Mock<IPaymentAttemptRepository>();
        var refunds = new Mock<IRefundRepository>();
        var transfers = new Mock<ITransferRepository>();
        var accounts = new Mock<IStudentPaymentAccountRepository>();
        var facts = new Mock<IPayoutFactsReader>();
        var provider = MockProvider();
        var tx = new Mock<IAppDbTransaction>();

        var payment = new Payment
        {
            Id = 45,
            ShiftId = ShiftId,
            EmployerUserId = EmployerId,
            StudentUserId = StudentId,
            ApplicationId = ApplicationId,
            SlotNumber = 1,
            Amount = 1000m,
            Currency = "INR",
            Provider = "Razorpay",
            Status = PaymentStatus.Funded,
            PaidAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
        };
        payments.Setup(p => p.GetByIdAsync(45, It.IsAny<CancellationToken>())).ReturnsAsync(payment);
        refunds
            .Setup(r => r.ListByPaymentIdAsync(45, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Refund>());
        transfers
            .Setup(t => t.ListByPaymentIdAsync(45, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Transfer>());
        attempts
            .Setup(a => a.ListByPaymentIdAsync(45, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new List<PaymentAttempt>
                {
                    new()
                    {
                        Id = 1,
                        PaymentId = 45,
                        AttemptNumber = 1,
                        Provider = "Razorpay",
                        ProviderPaymentId = "pay_1",
                        ProviderOrderId = "order_1",
                        IdempotencyKey = "k",
                        Status = PaymentAttemptStatus.Succeeded,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                        RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
                    },
                }
            );

        var service = new TransferService(
            payments.Object,
            attempts.Object,
            refunds.Object,
            transfers.Object,
            accounts.Object,
            facts.Object,
            provider.Object,
            tx.Object,
            Microsoft.Extensions.Options.Options.Create(new TransfersOptions { Enabled = enabled }),
            NullLogger<TransferService>.Instance
        );
        return new TransferHarness(service, facts, accounts);
    }

    private static void SetupEligibleTransferMocks(TransferHarness harness)
    {
        harness.Accounts
            .Setup(a =>
                a.GetCurrentByStudentAndProviderAsync(
                    StudentId,
                    "Razorpay",
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new StudentPaymentAccount
                {
                    Id = 5,
                    StudentUserId = StudentId,
                    Provider = "Razorpay",
                    ProviderAccountId = "acc_1",
                    AccountStatus = StudentPaymentAccountStatus.Active,
                    IsCurrent = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                    RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
                }
            );
        harness.Facts
            .Setup(f => f.GetApplicationFactsAsync(ApplicationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new PayoutApplicationFacts
                {
                    ApplicationId = ApplicationId,
                    ShiftId = ShiftId,
                    StudentUserId = StudentId,
                    Status = 4,
                    HiredAt = DateTime.UtcNow,
                    ShiftExists = true,
                }
            );
        harness.Facts
            .Setup(f =>
                f.GetAttendanceByApplicationAsync(ApplicationId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                new PayoutAttendanceFacts
                {
                    ApplicationId = ApplicationId,
                    CheckedInAt = DateTime.UtcNow.AddHours(-3),
                    CheckedOutAt = DateTime.UtcNow,
                }
            );
    }
}
