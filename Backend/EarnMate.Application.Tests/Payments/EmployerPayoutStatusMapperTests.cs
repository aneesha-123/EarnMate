using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Application.Tests.Payments;

public class EmployerPayoutStatusMapperTests
{
    [Fact]
    public void Ready_WhenEligibleAndFeatureEnabled()
    {
        var (label, enabled, reason) = EmployerPayoutStatusMapper.Map(
            transfersFeatureEnabled: true,
            isEligible: true,
            remainingAmount: 800m,
            blockingReasons: Array.Empty<string>(),
            latestTransferStatus: null
        );

        Assert.Equal(EmployerPayoutStatusMapper.ReadyToPay, label);
        Assert.True(enabled);
        Assert.Null(reason);
    }

    [Fact]
    public void TransfersUnavailable_WhenFeatureDisabledEvenIfEligible()
    {
        var (label, enabled, reason) = EmployerPayoutStatusMapper.Map(
            transfersFeatureEnabled: false,
            isEligible: true,
            remainingAmount: 800m,
            blockingReasons: Array.Empty<string>(),
            latestTransferStatus: null
        );

        Assert.Equal(EmployerPayoutStatusMapper.TransfersUnavailable, label);
        Assert.False(enabled);
        Assert.Equal(EmployerPayoutStatusMapper.TransfersUnavailable, reason);
    }

    [Fact]
    public void WaitingForCheckout_WhenWorkNotCompleted()
    {
        var (label, enabled, _) = EmployerPayoutStatusMapper.Map(
            transfersFeatureEnabled: true,
            isEligible: false,
            remainingAmount: 800m,
            blockingReasons: new[]
            {
                "Work is not completed (employer QR check-in and check-out are both required).",
            },
            latestTransferStatus: null
        );

        Assert.Equal(EmployerPayoutStatusMapper.WaitingForCheckout, label);
        Assert.False(enabled);
    }

    [Fact]
    public void Paid_OnlyWhenTransferSucceeded()
    {
        var (label, enabled, _) = EmployerPayoutStatusMapper.Map(
            transfersFeatureEnabled: true,
            isEligible: true,
            remainingAmount: 0m,
            blockingReasons: Array.Empty<string>(),
            latestTransferStatus: TransferStatus.Succeeded
        );

        Assert.Equal(EmployerPayoutStatusMapper.Paid, label);
        Assert.False(enabled);
    }

    [Fact]
    public void Processing_DisablesPay()
    {
        var (label, enabled, _) = EmployerPayoutStatusMapper.Map(
            transfersFeatureEnabled: true,
            isEligible: true,
            remainingAmount: 800m,
            blockingReasons: Array.Empty<string>(),
            latestTransferStatus: TransferStatus.Processing
        );

        Assert.Equal(EmployerPayoutStatusMapper.Processing, label);
        Assert.False(enabled);
    }
}
