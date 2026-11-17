namespace EarnMate.Application.Payments;

/// <summary>
/// Typed view of <c>PaymentWebhookEvent.PayloadMinimized</c> as produced by ingress.
/// Identifiers are Razorpay provider ids — never EarnMate database ids.
/// </summary>
public sealed class RazorpayWebhookParsedPayload
{
    public required string EventType { get; init; }

    /// <summary>Razorpay payment id (<c>pay_…</c>), from minimized <c>payment_id</c>.</summary>
    public string? ProviderPaymentId { get; init; }

    /// <summary>Razorpay order id (<c>order_…</c>), from minimized <c>order_id</c>.</summary>
    public string? ProviderOrderId { get; init; }

    /// <summary>
    /// Razorpay entity id from minimized <c>entity_id</c>.
    /// Ingress sets this only from <c>payload.order.entity.id</c> (order events);
    /// payment-only deliveries leave it null — do not treat as a payment id.
    /// </summary>
    public string? ProviderEntityId { get; init; }

    /// <summary>Razorpay refund id (<c>rfnd_…</c>), from minimized <c>refund_id</c>.</summary>
    public string? ProviderRefundId { get; init; }

    /// <summary>Razorpay transfer id, from minimized <c>transfer_id</c> when present.</summary>
    public string? ProviderTransferId { get; init; }

    /// <summary>
    /// Razorpay linked account id (<c>acc_…</c>), from minimized <c>linked_account_id</c>
    /// (top-level account_id or merchant_product.entity.merchant_id).
    /// </summary>
    public string? ProviderLinkedAccountId { get; init; }

    public bool IsRecognizedLifecycleEvent { get; init; }
}

/// <summary>
/// Parse classification for later orchestration. Does not decide retry vs permanent failure.
/// </summary>
public enum RazorpayWebhookParseStatus
{
    /// <summary>JSON/structure cannot be interpreted safely.</summary>
    Malformed = 1,

    /// <summary>Valid delivery of an unrecognized event type.</summary>
    ValidUnsupportedEvent = 2,

    /// <summary>Recognized lifecycle event missing identifiers later handlers will need.</summary>
    RecognizedIncompleteIdentifiers = 3,

    /// <summary>Recognized lifecycle event with the identifiers expected for that type.</summary>
    ValidSupportedEvent = 4,
}

public sealed class RazorpayWebhookParseResult
{
    public required RazorpayWebhookParseStatus Status { get; init; }

    public RazorpayWebhookParsedPayload? Payload { get; init; }

    public string? Error { get; init; }

    public static RazorpayWebhookParseResult Malformed(string error) =>
        new() { Status = RazorpayWebhookParseStatus.Malformed, Error = error };

    public static RazorpayWebhookParseResult FromPayload(
        RazorpayWebhookParseStatus status,
        RazorpayWebhookParsedPayload payload,
        string? error = null
    ) =>
        new()
        {
            Status = status,
            Payload = payload,
            Error = error,
        };
}
