namespace EarnMate.Application.Payments;

/// <summary>
/// Event-specific Razorpay webhook handling.
/// Does not claim/complete webhook rows and does not use HTTP/JWT context.
/// </summary>
public interface IRazorpayWebhookEventHandler
{
    /// <summary>
    /// Parses minimized ingress JSON and applies event-specific policy.
    /// </summary>
    Task<WebhookEventHandleResult> HandleMinimizedPayloadAsync(
        string? payloadMinimized,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Applies event-specific policy to an already-parsed minimized payload.
    /// </summary>
    Task<WebhookEventHandleResult> HandleParsedAsync(
        RazorpayWebhookParseResult parseResult,
        CancellationToken cancellationToken = default
    );
}
