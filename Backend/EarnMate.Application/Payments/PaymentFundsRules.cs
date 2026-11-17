using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Application.Payments;

/// <summary>
/// Shared refund + transfer reservation math for one Payment.
/// Pending refunds and pending/uncertain transfers both reserve funds;
/// only confirmed successes permanently consume them.
/// </summary>
public static class PaymentFundsRules
{
    public static bool RefundReserves(RefundStatus status) =>
        status is RefundStatus.Created or RefundStatus.Pending;

    public static bool RefundConsumed(RefundStatus status) => status == RefundStatus.Processed;

    /// <summary>
    /// Created (incl. ambiguous provider outcomes), Initiated, and Processing reserve funds.
    /// </summary>
    public static bool TransferReserves(TransferStatus status) =>
        status
            is TransferStatus.Created
                or TransferStatus.Initiated
                or TransferStatus.Processing;

    public static bool TransferConsumed(TransferStatus status) =>
        status == TransferStatus.Succeeded;

    public static decimal SumRefundConsumed(IEnumerable<Refund> refunds) =>
        refunds.Where(r => RefundConsumed(r.Status)).Sum(r => r.Amount);

    public static decimal SumRefundReserved(IEnumerable<Refund> refunds) =>
        refunds.Where(r => RefundReserves(r.Status)).Sum(r => r.Amount);

    public static decimal SumTransferConsumed(IEnumerable<Transfer> transfers) =>
        transfers.Where(t => TransferConsumed(t.TransferStatus)).Sum(t => t.Amount);

    public static decimal SumTransferReserved(IEnumerable<Transfer> transfers) =>
        transfers.Where(t => TransferReserves(t.TransferStatus)).Sum(t => t.Amount);

    /// <summary>
    /// Funds still available for a new refund or transfer reservation.
    /// </summary>
    public static decimal RemainingAvailable(
        decimal paymentAmount,
        IEnumerable<Refund> refunds,
        IEnumerable<Transfer> transfers
    )
    {
        var remaining =
            paymentAmount
            - SumRefundConsumed(refunds)
            - SumRefundReserved(refunds)
            - SumTransferConsumed(transfers)
            - SumTransferReserved(transfers);
        return remaining < 0 ? 0 : remaining;
    }

    /// <summary>
    /// Hard financial invariants for one Payment. Returns empty when healthy.
    /// </summary>
    public static IReadOnlyList<string> ValidateInvariants(
        decimal paymentAmount,
        string paymentCurrency,
        IEnumerable<Refund> refunds,
        IEnumerable<Transfer> transfers
    )
    {
        var refundList = refunds.ToList();
        var transferList = transfers.ToList();
        var errors = new List<string>();

        if (paymentAmount < 0m)
        {
            errors.Add("Payment.Amount must not be negative.");
        }

        if (SumRefundConsumed(refundList) > paymentAmount)
        {
            errors.Add("Successful refunds exceed Payment.Amount.");
        }

        if (SumTransferConsumed(transferList) > paymentAmount)
        {
            errors.Add("Successful transfers exceed Payment.Amount.");
        }

        var committed =
            SumRefundConsumed(refundList)
            + SumRefundReserved(refundList)
            + SumTransferConsumed(transferList)
            + SumTransferReserved(transferList);
        if (committed > paymentAmount)
        {
            errors.Add(
                "Sum of reserved and consumed refunds/transfers exceeds Payment.Amount."
            );
        }

        foreach (var refund in refundList)
        {
            if (!string.Equals(refund.Currency, paymentCurrency, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"Refund {refund.Id} currency mismatch.");
            }

            if (refund.Amount <= 0m)
            {
                errors.Add($"Refund {refund.Id} amount must be positive.");
            }
        }

        foreach (var transfer in transferList)
        {
            if (
                !string.Equals(
                    transfer.Currency,
                    paymentCurrency,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                errors.Add($"Transfer {transfer.Id} currency mismatch.");
            }

            if (transfer.Amount <= 0m)
            {
                errors.Add($"Transfer {transfer.Id} amount must be positive.");
            }
        }

        return errors;
    }
}
