using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Application.Tests.Payments;

public class PaymentFundsInvariantTests
{
    [Fact]
    public void Healthy_Payment_HasNoInvariantErrors()
    {
        var errors = PaymentFundsRules.ValidateInvariants(
            1000m,
            "INR",
            new[] { new Refund { Id = 1, Amount = 200m, Currency = "INR", Status = RefundStatus.Processed } },
            new[]
            {
                new Transfer
                {
                    Id = 1,
                    Amount = 300m,
                    Currency = "INR",
                    TransferStatus = TransferStatus.Created,
                },
            }
        );

        Assert.Empty(errors);
        Assert.Equal(500m, PaymentFundsRules.RemainingAvailable(
            1000m,
            new[] { new Refund { Amount = 200m, Status = RefundStatus.Processed } },
            new[] { new Transfer { Amount = 300m, TransferStatus = TransferStatus.Created } }
        ));
    }

    [Fact]
    public void OverCommitted_RefundAndTransfer_FailsInvariant()
    {
        var errors = PaymentFundsRules.ValidateInvariants(
            1000m,
            "INR",
            new[] { new Refund { Id = 1, Amount = 600m, Currency = "INR", Status = RefundStatus.Pending } },
            new[]
            {
                new Transfer
                {
                    Id = 2,
                    Amount = 500m,
                    Currency = "INR",
                    TransferStatus = TransferStatus.Created,
                },
            }
        );

        Assert.Contains(errors, e => e.Contains("exceeds", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CurrencyMismatch_FailsInvariant()
    {
        var errors = PaymentFundsRules.ValidateInvariants(
            100m,
            "INR",
            new[] { new Refund { Id = 1, Amount = 10m, Currency = "USD", Status = RefundStatus.Created } },
            Array.Empty<Transfer>()
        );

        Assert.Contains(errors, e => e.Contains("currency", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void FailedRefundAndTransfer_DoNotCountTowardCommitment()
    {
        var errors = PaymentFundsRules.ValidateInvariants(
            1000m,
            "INR",
            new[] { new Refund { Id = 1, Amount = 900m, Currency = "INR", Status = RefundStatus.Failed } },
            new[]
            {
                new Transfer
                {
                    Id = 2,
                    Amount = 900m,
                    Currency = "INR",
                    TransferStatus = TransferStatus.Failed,
                },
            }
        );

        Assert.Empty(errors);
        Assert.Equal(
            1000m,
            PaymentFundsRules.RemainingAvailable(
                1000m,
                new[] { new Refund { Amount = 900m, Status = RefundStatus.Failed } },
                new[] { new Transfer { Amount = 900m, TransferStatus = TransferStatus.Failed } }
            )
        );
    }
}
