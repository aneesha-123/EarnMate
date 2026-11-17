namespace EarnMate.Application.Payments;

/// <summary>
/// Application-layer orchestration: claim → parse → handle → lease-owned complete/fail.
/// Does not host a background loop. Processes one repository-supported unit (by event id).
/// </summary>
public interface IRazorpayWebhookProcessor
{
    /// <summary>
    /// Atomically claims <paramref name="eventId"/> (if eligible) and processes it once.
    /// Returns <see cref="WebhookProcessingOutcome.NoEventAvailable"/> when the claim fails.
    /// </summary>
    Task<WebhookProcessingResult> ProcessEventAsync(
        int eventId,
        CancellationToken cancellationToken = default
    );
}
