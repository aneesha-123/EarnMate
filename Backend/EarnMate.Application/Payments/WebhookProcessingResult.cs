namespace EarnMate.Application.Payments;

/// <summary>
/// Outcome of one orchestrated webhook processing attempt (Phase 3B.3 Step 4).
/// </summary>
public enum WebhookProcessingOutcome
{
    /// <summary>TryClaim returned null — event not available for this worker.</summary>
    NoEventAvailable = 1,

    /// <summary>Handler confirmed capture; webhook marked Processed.</summary>
    CompletedProcessed = 2,

    /// <summary>
    /// Terminal non-funding or permanent business outcome; webhook marked Ignored
    /// via <c>TryMarkPermanentFailureAsync</c>.
    /// </summary>
    CompletedIgnored = 3,

    /// <summary>Retryable failure recorded with backoff (status Failed).</summary>
    FailedRetryScheduled = 4,

    /// <summary>Permanent failure recorded (status Ignored) after attempt limit or permanent class.</summary>
    FailedPermanent = 5,

    /// <summary>Complete/fail update rejected — ClaimToken/lease ownership lost.</summary>
    LeaseLost = 6,
}

public sealed class WebhookProcessingResult
{
    public required WebhookProcessingOutcome Outcome { get; init; }

    public int? EventId { get; init; }

    public string? EventType { get; init; }

    public int? ProcessingAttempts { get; init; }

    public WebhookEventHandleOutcome? HandlerOutcome { get; init; }

    public string? Reason { get; init; }

    public static WebhookProcessingResult Create(
        WebhookProcessingOutcome outcome,
        int? eventId = null,
        string? eventType = null,
        int? processingAttempts = null,
        WebhookEventHandleOutcome? handlerOutcome = null,
        string? reason = null
    ) =>
        new()
        {
            Outcome = outcome,
            EventId = eventId,
            EventType = eventType,
            ProcessingAttempts = processingAttempts,
            HandlerOutcome = handlerOutcome,
            Reason = reason,
        };
}
