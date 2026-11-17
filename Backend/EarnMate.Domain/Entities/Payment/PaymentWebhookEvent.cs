namespace EarnMate.Domain.Entities.Payment;

/// <summary>
/// Provider webhook intake record for idempotent processing.
/// Payload kept minimal; signature must be verified before trusting the event.
/// </summary>
public class PaymentWebhookEvent
{
    public int Id { get; set; }

    public string Provider { get; set; } = string.Empty;

    public string ProviderEventId { get; set; } = string.Empty;

    public string EventType { get; set; } = string.Empty;

    public int? RelatedPaymentId { get; set; }

    public PaymentWebhookProcessingStatus ProcessingStatus { get; set; }

    public bool SignatureVerified { get; set; }

    /// <summary>Minimized provider payload for debugging/retry. Avoid unnecessary PII.</summary>
    public string? PayloadMinimized { get; set; }

    public DateTime ReceivedAt { get; set; }

    public DateTime? ProcessedAt { get; set; }

    /// <summary>UTC timestamp when a worker successfully claimed this event.</summary>
    public DateTime? ProcessingStartedAt { get; set; }

    /// <summary>UTC lease expiry; also used as backoff gate for Failed retries.</summary>
    public DateTime? LockedUntil { get; set; }

    /// <summary>Opaque ownership token issued on claim; required for complete/fail.</summary>
    public Guid? ClaimToken { get; set; }

    public string? FailureReason { get; set; }

    public int ProcessingAttempts { get; set; }

    public Payment? RelatedPayment { get; set; }
}
