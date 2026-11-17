namespace EarnMate.Application.Payments;

public enum WebhookReceiptOutcome
{
    Accepted = 1,
    Duplicate = 2,
    InvalidSignature = 3,
    BadRequest = 4,
    ConfigurationError = 5,
    PersistenceFailed = 6,
}

public sealed class WebhookReceiptResult
{
    public WebhookReceiptOutcome Outcome { get; init; }

    public string? Error { get; init; }

    public int? InternalEventId { get; init; }

    public string? EventType { get; init; }

    public static WebhookReceiptResult Accepted(int internalEventId, string eventType) =>
        new()
        {
            Outcome = WebhookReceiptOutcome.Accepted,
            InternalEventId = internalEventId,
            EventType = eventType,
        };

    public static WebhookReceiptResult Duplicate(int? internalEventId, string? eventType) =>
        new()
        {
            Outcome = WebhookReceiptOutcome.Duplicate,
            InternalEventId = internalEventId,
            EventType = eventType,
        };

    public static WebhookReceiptResult InvalidSignature() =>
        new()
        {
            Outcome = WebhookReceiptOutcome.InvalidSignature,
            Error = "Webhook signature is invalid.",
        };

    public static WebhookReceiptResult BadRequest(string error) =>
        new() { Outcome = WebhookReceiptOutcome.BadRequest, Error = error };

    public static WebhookReceiptResult ConfigurationError(string error) =>
        new() { Outcome = WebhookReceiptOutcome.ConfigurationError, Error = error };

    public static WebhookReceiptResult PersistenceFailed(string error) =>
        new() { Outcome = WebhookReceiptOutcome.PersistenceFailed, Error = error };
}
