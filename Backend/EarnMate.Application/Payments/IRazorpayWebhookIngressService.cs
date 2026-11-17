namespace EarnMate.Application.Payments;

/// <summary>
/// Phase 3B.1: verify webhook signature and durably record the event. No payment state changes.
/// </summary>
public interface IRazorpayWebhookIngressService
{
    Task<WebhookReceiptResult> ReceiveAsync(
        string rawBody,
        string? signatureHeader,
        string? eventIdHeader,
        CancellationToken cancellationToken = default
    );
}
