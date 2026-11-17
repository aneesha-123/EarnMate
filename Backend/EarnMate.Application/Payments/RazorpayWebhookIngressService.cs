using System.Text.Json;
using EarnMate.Application.Contracts;
using EarnMate.Domain.Entities.Payment;
using Microsoft.Extensions.Logging;

namespace EarnMate.Application.Payments;

public class RazorpayWebhookIngressService : IRazorpayWebhookIngressService
{
    public const string ProviderName = "Razorpay";

    public static readonly HashSet<string> KnownPaymentLifecycleEvents = new(
        StringComparer.Ordinal
    )
    {
        "payment.captured",
        "payment.authorized",
        "payment.failed",
        "order.paid",
        "refund.created",
        "refund.processed",
        "refund.failed",
        "transfer.processed",
        "transfer.failed",
        "settlement.processed",
        // Verified Route linked-account product events:
        // https://razorpay.com/docs/webhooks/route
        "product.route.under_review",
        "product.route.needs_clarification",
        "product.route.activated",
        "account.activated",
        "account.under_review",
        "account.needs_clarification",
        "account.updated",
    };

    private readonly IPaymentProvider _provider;
    private readonly IPaymentWebhookEventRepository _webhookEvents;
    private readonly IPaymentRepository _payments;
    private readonly ILogger<RazorpayWebhookIngressService> _logger;

    public RazorpayWebhookIngressService(
        IPaymentProvider provider,
        IPaymentWebhookEventRepository webhookEvents,
        IPaymentRepository payments,
        ILogger<RazorpayWebhookIngressService> logger
    )
    {
        _provider = provider;
        _webhookEvents = webhookEvents;
        _payments = payments;
        _logger = logger;
    }

    public async Task<WebhookReceiptResult> ReceiveAsync(
        string rawBody,
        string? signatureHeader,
        string? eventIdHeader,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(signatureHeader))
        {
            return WebhookReceiptResult.BadRequest("X-Razorpay-Signature header is required.");
        }

        if (string.IsNullOrWhiteSpace(eventIdHeader))
        {
            return WebhookReceiptResult.BadRequest("x-razorpay-event-id header is required.");
        }

        if (string.IsNullOrEmpty(rawBody))
        {
            return WebhookReceiptResult.BadRequest("Webhook body is required.");
        }

        var providerEventId = eventIdHeader.Trim();
        if (providerEventId.Length > 150)
        {
            return WebhookReceiptResult.BadRequest("x-razorpay-event-id is too long.");
        }

        bool signatureValid;
        try
        {
            signatureValid = _provider.VerifyWebhookSignature(rawBody, signatureHeader.Trim());
        }
        catch (InvalidOperationException)
        {
            _logger.LogWarning(
                "Razorpay webhook configuration error while verifying signature for ProviderEventId {ProviderEventId}",
                providerEventId
            );
            return WebhookReceiptResult.ConfigurationError(
                "Razorpay WebhookSecret is not configured. Set Razorpay__WebhookSecret."
            );
        }

        if (!signatureValid)
        {
            _logger.LogWarning(
                "Razorpay webhook signature rejected for ProviderEventId {ProviderEventId}",
                providerEventId
            );
            return WebhookReceiptResult.InvalidSignature();
        }

        var existing = await _webhookEvents.GetByProviderEventIdAsync(
            ProviderName,
            providerEventId,
            cancellationToken
        );
        if (existing is not null)
        {
            _logger.LogInformation(
                "Duplicate Razorpay webhook ignored. InternalEventId {InternalEventId} ProviderEventId {ProviderEventId} EventType {EventType} Status {Status}",
                existing.Id,
                providerEventId,
                existing.EventType,
                existing.ProcessingStatus
            );
            return WebhookReceiptResult.Duplicate(existing.Id, existing.EventType);
        }

        if (!TryParseEventEnvelope(rawBody, out var eventType, out var payloadMinimized, out var parseError))
        {
            return WebhookReceiptResult.BadRequest(parseError ?? "Webhook JSON is invalid.");
        }

        if (eventType.Length > 150)
        {
            return WebhookReceiptResult.BadRequest("Webhook event type is too long.");
        }

        var now = DateTime.UtcNow;
        var row = new PaymentWebhookEvent
        {
            Provider = ProviderName,
            ProviderEventId = providerEventId,
            EventType = eventType,
            RelatedPaymentId = null,
            ProcessingStatus = PaymentWebhookProcessingStatus.Received,
            SignatureVerified = true,
            PayloadMinimized = Truncate(payloadMinimized, 4000),
            ReceivedAt = now,
            ProcessedAt = null,
            FailureReason = null,
            ProcessingAttempts = 0,
        };

        await _webhookEvents.AddAsync(row, cancellationToken);
        var save = await _payments.TrySaveChangesAsync(cancellationToken);

        switch (save.Outcome)
        {
            case PaymentSaveOutcome.Succeeded:
                _logger.LogInformation(
                    "Razorpay webhook accepted. InternalEventId {InternalEventId} ProviderEventId {ProviderEventId} EventType {EventType} KnownLifecycleEvent {Known}",
                    row.Id,
                    providerEventId,
                    eventType,
                    KnownPaymentLifecycleEvents.Contains(eventType)
                );
                return WebhookReceiptResult.Accepted(row.Id, eventType);

            case PaymentSaveOutcome.UniqueConstraintViolation:
            {
                var raced = await _webhookEvents.GetByProviderEventIdAsync(
                    ProviderName,
                    providerEventId,
                    cancellationToken
                );
                _logger.LogInformation(
                    "Razorpay webhook duplicate on insert. ProviderEventId {ProviderEventId} InternalEventId {InternalEventId}",
                    providerEventId,
                    raced?.Id
                );
                return WebhookReceiptResult.Duplicate(raced?.Id, raced?.EventType ?? eventType);
            }

            default:
                _logger.LogError(
                    save.Exception,
                    "Razorpay webhook persistence failed for ProviderEventId {ProviderEventId}",
                    providerEventId
                );
                return WebhookReceiptResult.PersistenceFailed(
                    "Webhook event could not be stored."
                );
        }
    }

    private static bool TryParseEventEnvelope(
        string rawBody,
        out string eventType,
        out string payloadMinimized,
        out string? error
    )
    {
        eventType = string.Empty;
        payloadMinimized = string.Empty;
        error = null;

        try
        {
            using var document = JsonDocument.Parse(rawBody);
            var root = document.RootElement;
            if (
                !root.TryGetProperty("event", out var eventProperty)
                || eventProperty.ValueKind != JsonValueKind.String
            )
            {
                error = "Webhook body is missing a string 'event' field.";
                return false;
            }

            eventType = eventProperty.GetString()?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(eventType))
            {
                error = "Webhook event type is empty.";
                return false;
            }

            string? paymentId = null;
            string? orderId = null;
            string? entityId = null;
            string? refundId = null;
            string? transferId = null;
            string? linkedAccountId = ReadString(root, "account_id");

            if (
                root.TryGetProperty("payload", out var payload)
                && payload.ValueKind == JsonValueKind.Object
            )
            {
                if (
                    payload.TryGetProperty("payment", out var paymentWrapper)
                    && paymentWrapper.TryGetProperty("entity", out var paymentEntity)
                )
                {
                    paymentId = ReadString(paymentEntity, "id");
                    orderId = ReadString(paymentEntity, "order_id");
                }

                if (
                    payload.TryGetProperty("order", out var orderWrapper)
                    && orderWrapper.TryGetProperty("entity", out var orderEntity)
                )
                {
                    orderId ??= ReadString(orderEntity, "id");
                    entityId = ReadString(orderEntity, "id");
                }

                if (
                    payload.TryGetProperty("refund", out var refundWrapper)
                    && refundWrapper.TryGetProperty("entity", out var refundEntity)
                )
                {
                    refundId = ReadString(refundEntity, "id");
                    paymentId ??= ReadString(refundEntity, "payment_id");
                }

                if (
                    payload.TryGetProperty("transfer", out var transferWrapper)
                    && transferWrapper.TryGetProperty("entity", out var transferEntity)
                )
                {
                    transferId = ReadString(transferEntity, "id");
                    paymentId ??= ReadString(transferEntity, "source");
                    paymentId ??= ReadString(transferEntity, "payment_id");
                }

                if (
                    payload.TryGetProperty("merchant_product", out var productWrapper)
                    && productWrapper.TryGetProperty("entity", out var productEntity)
                )
                {
                    linkedAccountId ??= ReadString(productEntity, "merchant_id");
                    entityId ??= ReadString(productEntity, "id");
                }
            }

            payloadMinimized = JsonSerializer.Serialize(
                new Dictionary<string, string?>
                {
                    ["event"] = eventType,
                    ["payment_id"] = paymentId,
                    ["order_id"] = orderId,
                    ["entity_id"] = entityId,
                    ["refund_id"] = refundId,
                    ["transfer_id"] = transferId,
                    ["linked_account_id"] = linkedAccountId,
                }
            );
            return true;
        }
        catch (JsonException)
        {
            error = "Webhook body is not valid JSON.";
            return false;
        }
    }

    private static string? ReadString(JsonElement element, string name)
    {
        if (
            element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(name, out var property)
            && property.ValueKind == JsonValueKind.String
        )
        {
            return property.GetString();
        }

        return null;
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (value is null)
        {
            return null;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
