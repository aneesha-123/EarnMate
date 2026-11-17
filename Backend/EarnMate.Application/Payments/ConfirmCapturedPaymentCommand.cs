namespace EarnMate.Application.Payments;

/// <summary>
/// System-level command to confirm a Razorpay-captured payment.
/// Callers must supply server-known association ids; amount/currency/captured are never client-authoritative.
/// </summary>
public sealed class ConfirmCapturedPaymentCommand
{
    public required int PaymentId { get; init; }

    public required int PaymentAttemptId { get; init; }

    public required string ProviderPaymentId { get; init; }

    public required string ProviderOrderId { get; init; }
}
