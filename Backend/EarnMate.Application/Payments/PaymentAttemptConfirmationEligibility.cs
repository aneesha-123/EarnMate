using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Application.Payments;

/// <summary>
/// Attempt-status policy for captured-payment confirmation.
/// Evidence: checkout/cancel treat Created, Pending, and TimedOut as unresolved open attempts
/// (order may exist after ambiguous create). Failed is a conclusive order-create failure without
/// ProviderOrderId. Cancelled attempts are closed. Succeeded is idempotent when already linked
/// to the same provider payment id.
/// </summary>
public static class PaymentAttemptConfirmationEligibility
{
    public static bool CanReceiveNewCapture(PaymentAttemptStatus status) =>
        status
            is PaymentAttemptStatus.Created
                or PaymentAttemptStatus.Pending
                or PaymentAttemptStatus.TimedOut;

    public static bool IsTerminalRejection(PaymentAttemptStatus status) =>
        status is PaymentAttemptStatus.Failed or PaymentAttemptStatus.Cancelled;

    public static bool IsAlreadySucceeded(PaymentAttemptStatus status) =>
        status == PaymentAttemptStatus.Succeeded;
}
