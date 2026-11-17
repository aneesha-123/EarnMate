using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Application.Tests.Payments;

public class PaymentLifecycleStateRulesTests
{
    [Fact]
    public void Funded_CannotDowngradeToPendingOrFailed()
    {
        Assert.False(
            PaymentLifecycleStateRules.CanTransitionPayment(
                PaymentStatus.Funded,
                PaymentStatus.Pending
            )
        );
        Assert.False(
            PaymentLifecycleStateRules.CanTransitionPayment(
                PaymentStatus.Funded,
                PaymentStatus.Failed
            )
        );
        Assert.False(
            PaymentLifecycleStateRules.CanTransitionPayment(
                PaymentStatus.Funded,
                PaymentStatus.AwaitingProviderConfirmation
            )
        );
    }

    [Fact]
    public void Funded_MayMoveToRefundStatuses()
    {
        Assert.True(
            PaymentLifecycleStateRules.CanTransitionPayment(
                PaymentStatus.Funded,
                PaymentStatus.PartiallyRefunded
            )
        );
        Assert.True(
            PaymentLifecycleStateRules.CanTransitionPayment(
                PaymentStatus.Funded,
                PaymentStatus.Refunded
            )
        );
    }

    [Fact]
    public void TerminalPayment_CannotChange()
    {
        Assert.False(
            PaymentLifecycleStateRules.CanTransitionPayment(
                PaymentStatus.Refunded,
                PaymentStatus.Funded
            )
        );
        Assert.False(
            PaymentLifecycleStateRules.CanTransitionPayment(
                PaymentStatus.Cancelled,
                PaymentStatus.Pending
            )
        );
    }

    [Fact]
    public void SucceededAttempt_CannotBecomeFailed()
    {
        Assert.False(
            PaymentLifecycleStateRules.CanTransitionAttempt(
                PaymentAttemptStatus.Succeeded,
                PaymentAttemptStatus.Failed
            )
        );
    }

    [Fact]
    public void PaymentFailedMutation_BlockedWhenFunded()
    {
        Assert.False(PaymentLifecycleStateRules.AllowsPaymentFailedMutation(PaymentStatus.Funded));
        Assert.True(PaymentLifecycleStateRules.AllowsPaymentFailedMutation(PaymentStatus.Pending));
    }

    [Theory]
    [InlineData(TransferStatus.Succeeded, TransferStatus.Failed, false)]
    [InlineData(TransferStatus.Failed, TransferStatus.Succeeded, false)]
    [InlineData(TransferStatus.Processing, TransferStatus.Succeeded, true)]
    public void TransferTerminal_NoDowngrade(TransferStatus from, TransferStatus to, bool allowed)
    {
        Assert.Equal(allowed, TransferStatusRules.CanTransitionTransfer(from, to));
    }

    [Fact]
    public void Settlement_NotInferredFromTransferSuccessAlone()
    {
        // Succeeded transfer may still have Pending/NotStarted settlement.
        Assert.True(
            TransferStatusRules.CanTransitionSettlement(
                SettlementStatus.NotStarted,
                SettlementStatus.Pending
            )
        );
        Assert.False(
            TransferStatusRules.CanTransitionSettlement(
                SettlementStatus.Settled,
                SettlementStatus.Pending
            )
        );
    }
}
