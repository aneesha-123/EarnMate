namespace EarnMate.Application.Payments;

/// <summary>
/// Parses persisted <c>PayloadMinimized</c> JSON into typed provider identifiers.
/// Does not confirm capture, fund payments, or access HTTP/database/SDK.
/// </summary>
public interface IRazorpayWebhookPayloadParser
{
    RazorpayWebhookParseResult ParseMinimizedPayload(string? payloadMinimized);
}
