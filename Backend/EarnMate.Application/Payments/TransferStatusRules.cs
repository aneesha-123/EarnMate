using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Application.Payments;

public static class TransferStatusRules
{
    public static bool IsTransferTerminal(TransferStatus status) =>
        status
            is TransferStatus.Succeeded
                or TransferStatus.Failed
                or TransferStatus.Reversed
                or TransferStatus.Cancelled;

    public static bool IsSettlementTerminal(SettlementStatus status) =>
        status
            is SettlementStatus.Settled
                or SettlementStatus.Failed
                or SettlementStatus.NotApplicable;

    public static bool CanTransitionTransfer(TransferStatus current, TransferStatus next)
    {
        if (current == next)
        {
            return true;
        }

        if (IsTransferTerminal(current))
        {
            return false;
        }

        return true;
    }

    public static bool CanTransitionSettlement(SettlementStatus current, SettlementStatus next)
    {
        if (current == next)
        {
            return true;
        }

        // Settled / Failed / NotApplicable are terminal — never downgrade or reinterpret.
        if (current is SettlementStatus.Settled or SettlementStatus.Failed or SettlementStatus.NotApplicable)
        {
            return false;
        }

        // NotStarted → Pending/Settled/Failed/NotApplicable; Pending → Settled/Failed/NotApplicable.
        // Transfer success alone must not imply Settled without an explicit settlement signal.
        return current switch
        {
            SettlementStatus.NotStarted => next
                is SettlementStatus.Pending
                    or SettlementStatus.Settled
                    or SettlementStatus.Failed
                    or SettlementStatus.NotApplicable,
            SettlementStatus.Pending => next
                is SettlementStatus.Settled
                    or SettlementStatus.Failed
                    or SettlementStatus.NotApplicable,
            _ => false,
        };
    }

    public static TransferStatus MapProviderTransferStatus(string? providerStatus)
    {
        if (string.IsNullOrWhiteSpace(providerStatus))
        {
            return TransferStatus.Processing;
        }

        if (
            string.Equals(providerStatus, "processed", StringComparison.OrdinalIgnoreCase)
            || string.Equals(providerStatus, "completed", StringComparison.OrdinalIgnoreCase)
            || string.Equals(providerStatus, "succeeded", StringComparison.OrdinalIgnoreCase)
        )
        {
            return TransferStatus.Succeeded;
        }

        if (
            string.Equals(providerStatus, "failed", StringComparison.OrdinalIgnoreCase)
            || string.Equals(providerStatus, "reversed", StringComparison.OrdinalIgnoreCase)
            || string.Equals(providerStatus, "cancelled", StringComparison.OrdinalIgnoreCase)
        )
        {
            return string.Equals(providerStatus, "reversed", StringComparison.OrdinalIgnoreCase)
                ? TransferStatus.Reversed
                : string.Equals(providerStatus, "cancelled", StringComparison.OrdinalIgnoreCase)
                    ? TransferStatus.Cancelled
                    : TransferStatus.Failed;
        }

        if (
            string.Equals(providerStatus, "created", StringComparison.OrdinalIgnoreCase)
            || string.Equals(providerStatus, "pending", StringComparison.OrdinalIgnoreCase)
        )
        {
            return TransferStatus.Initiated;
        }

        return TransferStatus.Processing;
    }

    public static SettlementStatus MapProviderSettlementStatus(string? providerStatus)
    {
        if (string.IsNullOrWhiteSpace(providerStatus))
        {
            return SettlementStatus.Pending;
        }

        if (
            string.Equals(providerStatus, "settled", StringComparison.OrdinalIgnoreCase)
            || string.Equals(providerStatus, "processed", StringComparison.OrdinalIgnoreCase)
        )
        {
            return SettlementStatus.Settled;
        }

        if (string.Equals(providerStatus, "failed", StringComparison.OrdinalIgnoreCase))
        {
            return SettlementStatus.Failed;
        }

        if (
            string.Equals(providerStatus, "not_applicable", StringComparison.OrdinalIgnoreCase)
            || string.Equals(providerStatus, "n/a", StringComparison.OrdinalIgnoreCase)
        )
        {
            return SettlementStatus.NotApplicable;
        }

        return SettlementStatus.Pending;
    }

    public static bool IsConfirmedFailure(TransferStatus status) =>
        status is TransferStatus.Failed or TransferStatus.Cancelled or TransferStatus.Reversed;
}
