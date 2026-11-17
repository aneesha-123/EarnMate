using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Application.Payments;

/// <summary>
/// Allowed payment / attempt transitions. Terminal financial states must not be downgraded
/// by stale browser callbacks or webhook events.
/// </summary>
public static class PaymentLifecycleStateRules
{
    public static bool IsPaymentTerminal(PaymentStatus status) =>
        status is PaymentStatus.Refunded or PaymentStatus.Cancelled or PaymentStatus.Failed;

    public static bool IsAttemptTerminal(PaymentAttemptStatus status) =>
        status
            is PaymentAttemptStatus.Succeeded
                or PaymentAttemptStatus.Failed
                or PaymentAttemptStatus.TimedOut
                or PaymentAttemptStatus.Cancelled;

    /// <summary>
    /// Whether an inbound provider/browser signal may move Payment to <paramref name="next"/>.
    /// Funded is never unfunded by payment.failed. Refunded/Cancelled/Failed stay terminal.
    /// </summary>
    public static bool CanTransitionPayment(PaymentStatus current, PaymentStatus next)
    {
        if (current == next)
        {
            return true;
        }

        if (IsPaymentTerminal(current))
        {
            return false;
        }

        // Confirmed funding cannot be rolled back to pending/awaiting/failed/cancelled by events.
        if (current == PaymentStatus.Funded)
        {
            return next is PaymentStatus.PartiallyRefunded or PaymentStatus.Refunded;
        }

        if (current == PaymentStatus.PartiallyRefunded)
        {
            return next is PaymentStatus.PartiallyRefunded or PaymentStatus.Refunded or PaymentStatus.Funded;
        }

        return next switch
        {
            PaymentStatus.Pending => current is PaymentStatus.Cancelled, // reactivation path only
            PaymentStatus.AwaitingProviderConfirmation => current is PaymentStatus.Pending,
            PaymentStatus.Funded => current
                is PaymentStatus.Pending
                    or PaymentStatus.AwaitingProviderConfirmation,
            PaymentStatus.Cancelled => current is PaymentStatus.Pending,
            PaymentStatus.Failed => current
                is PaymentStatus.Pending
                    or PaymentStatus.AwaitingProviderConfirmation,
            _ => false,
        };
    }

    public static bool CanTransitionAttempt(PaymentAttemptStatus current, PaymentAttemptStatus next)
    {
        if (current == next)
        {
            return true;
        }

        if (IsAttemptTerminal(current))
        {
            // Succeeded must never become Failed/TimedOut/Cancelled from a late event.
            return false;
        }

        return next switch
        {
            PaymentAttemptStatus.Pending => current is PaymentAttemptStatus.Created,
            PaymentAttemptStatus.Succeeded => current
                is PaymentAttemptStatus.Created
                    or PaymentAttemptStatus.Pending,
            PaymentAttemptStatus.Failed => current
                is PaymentAttemptStatus.Created
                    or PaymentAttemptStatus.Pending,
            PaymentAttemptStatus.TimedOut => current
                is PaymentAttemptStatus.Created
                    or PaymentAttemptStatus.Pending,
            PaymentAttemptStatus.Cancelled => current
                is PaymentAttemptStatus.Created
                    or PaymentAttemptStatus.Pending,
            _ => false,
        };
    }

    /// <summary>
    /// payment.failed must not mutate a Funded payment or Succeeded attempt.
    /// </summary>
    public static bool AllowsPaymentFailedMutation(PaymentStatus paymentStatus) =>
        paymentStatus
            is not (
                PaymentStatus.Funded
                or PaymentStatus.PartiallyRefunded
                or PaymentStatus.Refunded
            );
}
