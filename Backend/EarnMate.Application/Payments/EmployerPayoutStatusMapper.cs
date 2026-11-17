using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Application.Payments;

/// <summary>
/// Maps eligibility + latest transfer into employer-roster presentation strings.
/// Display only — authorization remains in TransferService.
/// </summary>
public static class EmployerPayoutStatusMapper
{
    public const string ReadyToPay = "Ready to pay";
    public const string WaitingForCheckout = "Waiting for checkout";
    public const string PayAfterCompletion = "Pay available after shift completion";
    public const string AccountNotReady = "Payout account not ready";
    public const string TransfersUnavailable = "Transfers are currently unavailable";
    public const string NotEligible = "Not eligible";
    public const string TransferInitiated = "Transfer initiated";
    public const string Processing = "Processing";
    public const string Paid = "Paid";
    public const string TransferFailed = "Transfer failed";
    public const string NoPayment = "No allocated payment";

    public static (
        string StatusLabel,
        bool PayButtonEnabled,
        string? DisabledReason
    ) Map(
        bool transfersFeatureEnabled,
        bool isEligible,
        decimal remainingAmount,
        IReadOnlyList<string> blockingReasons,
        TransferStatus? latestTransferStatus
    )
    {
        if (latestTransferStatus == TransferStatus.Succeeded)
        {
            return (Paid, false, null);
        }

        if (
            latestTransferStatus
            is TransferStatus.Created
                or TransferStatus.Initiated
                or TransferStatus.Processing
        )
        {
            var label =
                latestTransferStatus == TransferStatus.Created
                    ? TransferInitiated
                    : Processing;
            return (label, false, "A transfer is already in progress for this payment.");
        }

        if (latestTransferStatus is TransferStatus.Failed or TransferStatus.Cancelled or TransferStatus.Reversed)
        {
            // May become eligible again after confirmed failure (funds released).
            if (!transfersFeatureEnabled)
            {
                return (TransfersUnavailable, false, TransfersUnavailable);
            }

            if (isEligible && remainingAmount > 0m)
            {
                return (ReadyToPay, true, null);
            }

            return MapBlocked(blockingReasons, remainingAmount, transfersFeatureEnabled, TransferFailed);
        }

        if (!transfersFeatureEnabled)
        {
            // Still show amount when known; keep Pay disabled.
            if (isEligible && remainingAmount > 0m)
            {
                return (TransfersUnavailable, false, TransfersUnavailable);
            }

            return MapBlocked(blockingReasons, remainingAmount, transfersFeatureEnabled, TransfersUnavailable);
        }

        if (isEligible && remainingAmount > 0m)
        {
            return (ReadyToPay, true, null);
        }

        return MapBlocked(blockingReasons, remainingAmount, transfersFeatureEnabled, NotEligible);
    }

    private static (string StatusLabel, bool PayButtonEnabled, string? DisabledReason) MapBlocked(
        IReadOnlyList<string> blockingReasons,
        decimal remainingAmount,
        bool transfersFeatureEnabled,
        string fallbackLabel
    )
    {
        var joined = string.Join(" ", blockingReasons);

        if (
            blockingReasons.Any(r =>
                r.Contains("check-out", StringComparison.OrdinalIgnoreCase)
                || r.Contains("checkout", StringComparison.OrdinalIgnoreCase)
            )
            && blockingReasons.Any(r =>
                r.Contains("check-in", StringComparison.OrdinalIgnoreCase)
                    || r.Contains("Work is not completed", StringComparison.OrdinalIgnoreCase)
                    || r.Contains("Work-completion", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            // Both missing vs only checkout — prefer specific messages.
        }

        if (
            blockingReasons.Any(r =>
                r.Contains("check-out", StringComparison.OrdinalIgnoreCase)
                || r.Contains("Work is not completed", StringComparison.OrdinalIgnoreCase)
            )
            && !blockingReasons.Any(r =>
                r.Contains("Work-completion evidence is missing", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            return (WaitingForCheckout, false, WaitingForCheckout);
        }

        if (
            blockingReasons.Any(r =>
                r.Contains("Work-completion evidence is missing", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            return (PayAfterCompletion, false, PayAfterCompletion);
        }

        if (
            blockingReasons.Any(r =>
                r.Contains("payout account", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            return (AccountNotReady, false, AccountNotReady);
        }

        if (!transfersFeatureEnabled)
        {
            return (TransfersUnavailable, false, TransfersUnavailable);
        }

        if (remainingAmount <= 0m)
        {
            return (NotEligible, false, "No remaining transferable balance.");
        }

        var reason = string.IsNullOrWhiteSpace(joined) ? fallbackLabel : joined;
        return (fallbackLabel, false, reason);
    }
}
