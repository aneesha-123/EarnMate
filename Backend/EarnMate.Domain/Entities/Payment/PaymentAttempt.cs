namespace EarnMate.Domain.Entities.Payment;

/// <summary>
/// One checkout/order attempt for a logical Payment.
/// Provider order and payment IDs are optional and may not map 1:1 to attempts.
/// </summary>
public class PaymentAttempt
{
    public int Id { get; set; }

    public int PaymentId { get; set; }

    public int AttemptNumber { get; set; }

    public string Provider { get; set; } = string.Empty;

    /// <summary>Provider order reference when known. Lifecycle may differ from ProviderPaymentId.</summary>
    public string? ProviderOrderId { get; set; }

    /// <summary>Provider payment/capture reference when known.</summary>
    public string? ProviderPaymentId { get; set; }

    public string IdempotencyKey { get; set; } = string.Empty;

    public PaymentAttemptStatus Status { get; set; }

    public string? FailureCode { get; set; }

    public string? FailureReason { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public Payment Payment { get; set; } = null!;
}
