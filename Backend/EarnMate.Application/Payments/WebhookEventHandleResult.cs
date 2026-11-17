namespace EarnMate.Application.Payments;

/// <summary>
/// Outcome of event-specific webhook handling (Step 3).
/// Does not update webhook claim lifecycle — that belongs to the future orchestrator.
/// </summary>
public enum WebhookEventHandleOutcome
{
    /// <summary>Minimized payload could not be parsed.</summary>
    MalformedPayload = 1,

    /// <summary>Unknown or unsupported Razorpay event type.</summary>
    UnsupportedEvent = 2,

    /// <summary>Recognized event missing required provider identifiers.</summary>
    MissingIdentifiers = 3,

    /// <summary>No PaymentAttempt maps to the Razorpay identifiers.</summary>
    AttemptNotFound = 4,

    /// <summary>Mapped attempt's EarnMate Payment was not found.</summary>
    PaymentNotFound = 5,

    /// <summary>
    /// order.paid (or similar) cannot fund until a real ProviderPaymentId is resolved
    /// via an authoritative capability (none exists on IPaymentProvider today).
    /// </summary>
    RequiresOrderPaymentResolution = 6,

    /// <summary>Shared confirmation funded or idempotently re-confirmed the payment.</summary>
    ConfirmationSucceeded = 7,

    /// <summary>Shared confirmation rejected the capture (validation / state).</summary>
    ConfirmationRejected = 8,

    /// <summary>Identifier or confirmation conflict (including uniqueness clashes).</summary>
    ConfirmationConflict = 9,

    /// <summary>
    /// Explicit non-funding lifecycle event (authorized / failed).
    /// No Payment or PaymentAttempt mutation.
    /// </summary>
    IgnoredNonFunding = 10,

    /// <summary>Refund status applied (or idempotently re-applied).</summary>
    RefundApplied = 11,

    /// <summary>No local Refund matches the provider refund id.</summary>
    RefundNotFound = 12,

    /// <summary>Transfer status applied (or idempotently re-applied).</summary>
    TransferApplied = 13,

    /// <summary>No local Transfer matches the provider transfer id.</summary>
    TransferNotFound = 14,

    /// <summary>Route linked-account status applied (or idempotently re-applied).</summary>
    RouteAccountApplied = 15,

    /// <summary>No local StudentPaymentAccount matches the provider linked account id.</summary>
    RouteAccountNotFound = 16,
}

public sealed class WebhookEventHandleResult
{
    public required WebhookEventHandleOutcome Outcome { get; init; }

    public string? EventType { get; init; }

    public int? PaymentId { get; init; }

    public int? PaymentAttemptId { get; init; }

    public string? Reason { get; init; }

    public static WebhookEventHandleResult Create(
        WebhookEventHandleOutcome outcome,
        string? eventType = null,
        int? paymentId = null,
        int? attemptId = null,
        string? reason = null
    ) =>
        new()
        {
            Outcome = outcome,
            EventType = eventType,
            PaymentId = paymentId,
            PaymentAttemptId = attemptId,
            Reason = reason,
        };
}
