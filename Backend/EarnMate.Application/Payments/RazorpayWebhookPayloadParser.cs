using System.Text.Json;

namespace EarnMate.Application.Payments;

/// <summary>
/// Reads the minimized contract produced by <see cref="RazorpayWebhookIngressService"/>:
/// <c>event</c>, <c>payment_id</c>, <c>order_id</c>, <c>entity_id</c>, <c>refund_id</c>.
/// </summary>
public sealed class RazorpayWebhookPayloadParser : IRazorpayWebhookPayloadParser
{
    private static readonly HashSet<string> PaymentLifecycleEvents = new(StringComparer.Ordinal)
    {
        "payment.captured",
        "payment.authorized",
        "payment.failed",
    };

    private static readonly HashSet<string> OrderLifecycleEvents = new(StringComparer.Ordinal)
    {
        "order.paid",
    };

    private static readonly HashSet<string> RefundLifecycleEvents = new(StringComparer.Ordinal)
    {
        "refund.created",
        "refund.processed",
        "refund.failed",
    };

    private static readonly HashSet<string> TransferLifecycleEvents = new(StringComparer.Ordinal)
    {
        "transfer.processed",
        "transfer.failed",
        "settlement.processed",
    };

    private static readonly HashSet<string> RouteAccountLifecycleEvents =
        new(StringComparer.Ordinal)
        {
            "product.route.under_review",
            "product.route.needs_clarification",
            "product.route.activated",
            "account.activated",
            "account.under_review",
            "account.needs_clarification",
            "account.updated",
        };

    public RazorpayWebhookParseResult ParseMinimizedPayload(string? payloadMinimized)
    {
        if (string.IsNullOrWhiteSpace(payloadMinimized))
        {
            return RazorpayWebhookParseResult.Malformed("Webhook minimized payload is empty.");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(payloadMinimized);
        }
        catch (JsonException)
        {
            return RazorpayWebhookParseResult.Malformed(
                "Webhook minimized payload is not valid JSON."
            );
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return RazorpayWebhookParseResult.Malformed(
                    "Webhook minimized payload must be a JSON object."
                );
            }

            if (!TryReadRequiredEventType(root, out var eventType, out var eventError))
            {
                return RazorpayWebhookParseResult.Malformed(
                    eventError ?? "Webhook event type is invalid."
                );
            }

            if (!TryReadOptionalString(root, "payment_id", out var paymentId, out var paymentError))
            {
                return RazorpayWebhookParseResult.Malformed(paymentError!);
            }

            if (!TryReadOptionalString(root, "order_id", out var orderId, out var orderError))
            {
                return RazorpayWebhookParseResult.Malformed(orderError!);
            }

            if (!TryReadOptionalString(root, "entity_id", out var entityId, out var entityError))
            {
                return RazorpayWebhookParseResult.Malformed(entityError!);
            }

            if (!TryReadOptionalString(root, "refund_id", out var refundId, out var refundError))
            {
                return RazorpayWebhookParseResult.Malformed(refundError!);
            }

            if (!TryReadOptionalString(root, "transfer_id", out var transferId, out var transferError))
            {
                return RazorpayWebhookParseResult.Malformed(transferError!);
            }

            if (
                !TryReadOptionalString(
                    root,
                    "linked_account_id",
                    out var linkedAccountId,
                    out var linkedAccountError
                )
            )
            {
                return RazorpayWebhookParseResult.Malformed(linkedAccountError!);
            }

            var isPaymentLifecycle = PaymentLifecycleEvents.Contains(eventType);
            var isOrderLifecycle = OrderLifecycleEvents.Contains(eventType);
            var isRefundLifecycle = RefundLifecycleEvents.Contains(eventType);
            var isTransferLifecycle = TransferLifecycleEvents.Contains(eventType);
            var isRouteAccountLifecycle = RouteAccountLifecycleEvents.Contains(eventType);
            var isRecognized =
                isPaymentLifecycle
                || isOrderLifecycle
                || isRefundLifecycle
                || isTransferLifecycle
                || isRouteAccountLifecycle;

            var payload = new RazorpayWebhookParsedPayload
            {
                EventType = eventType,
                ProviderPaymentId = NormalizeId(paymentId),
                ProviderOrderId = NormalizeId(orderId),
                ProviderEntityId = NormalizeId(entityId),
                ProviderRefundId = NormalizeId(refundId),
                ProviderTransferId = NormalizeId(transferId),
                ProviderLinkedAccountId = NormalizeId(linkedAccountId),
                IsRecognizedLifecycleEvent = isRecognized,
            };

            if (!isRecognized)
            {
                return RazorpayWebhookParseResult.FromPayload(
                    RazorpayWebhookParseStatus.ValidUnsupportedEvent,
                    payload
                );
            }

            if (isRefundLifecycle)
            {
                if (string.IsNullOrWhiteSpace(payload.ProviderRefundId))
                {
                    return RazorpayWebhookParseResult.FromPayload(
                        RazorpayWebhookParseStatus.RecognizedIncompleteIdentifiers,
                        payload,
                        "Recognized refund event is missing refund_id."
                    );
                }

                return RazorpayWebhookParseResult.FromPayload(
                    RazorpayWebhookParseStatus.ValidSupportedEvent,
                    payload
                );
            }

            if (isTransferLifecycle)
            {
                if (string.IsNullOrWhiteSpace(payload.ProviderTransferId))
                {
                    return RazorpayWebhookParseResult.FromPayload(
                        RazorpayWebhookParseStatus.RecognizedIncompleteIdentifiers,
                        payload,
                        "Recognized transfer/settlement event is missing transfer_id."
                    );
                }

                return RazorpayWebhookParseResult.FromPayload(
                    RazorpayWebhookParseStatus.ValidSupportedEvent,
                    payload
                );
            }

            if (isRouteAccountLifecycle)
            {
                if (string.IsNullOrWhiteSpace(payload.ProviderLinkedAccountId))
                {
                    return RazorpayWebhookParseResult.FromPayload(
                        RazorpayWebhookParseStatus.RecognizedIncompleteIdentifiers,
                        payload,
                        "Recognized Route account event is missing linked_account_id."
                    );
                }

                return RazorpayWebhookParseResult.FromPayload(
                    RazorpayWebhookParseStatus.ValidSupportedEvent,
                    payload
                );
            }

            if (isPaymentLifecycle)
            {
                if (string.IsNullOrWhiteSpace(payload.ProviderPaymentId))
                {
                    return RazorpayWebhookParseResult.FromPayload(
                        RazorpayWebhookParseStatus.RecognizedIncompleteIdentifiers,
                        payload,
                        "Recognized payment event is missing payment_id."
                    );
                }

                if (string.IsNullOrWhiteSpace(payload.ProviderOrderId))
                {
                    return RazorpayWebhookParseResult.FromPayload(
                        RazorpayWebhookParseStatus.RecognizedIncompleteIdentifiers,
                        payload,
                        "Recognized payment event is missing order_id."
                    );
                }

                // entity_id is intentionally optional: ingress only populates it from order entities.
                return RazorpayWebhookParseResult.FromPayload(
                    RazorpayWebhookParseStatus.ValidSupportedEvent,
                    payload
                );
            }

            // order.paid — order_id required; payment_id optional.
            // entity_id is order-scoped when present (ingress); never treat it as a payment id
            // and never copy it into ProviderOrderId.
            if (string.IsNullOrWhiteSpace(payload.ProviderOrderId))
            {
                return RazorpayWebhookParseResult.FromPayload(
                    RazorpayWebhookParseStatus.RecognizedIncompleteIdentifiers,
                    payload,
                    "Recognized order event is missing order_id."
                );
            }

            return RazorpayWebhookParseResult.FromPayload(
                RazorpayWebhookParseStatus.ValidSupportedEvent,
                payload
            );
        }
    }

    private static bool TryReadRequiredEventType(
        JsonElement root,
        out string eventType,
        out string? error
    )
    {
        eventType = string.Empty;
        error = null;

        if (!root.TryGetProperty("event", out var eventProperty))
        {
            error = "Webhook minimized payload is missing event.";
            return false;
        }

        if (eventProperty.ValueKind == JsonValueKind.Null)
        {
            error = "Webhook event name is null.";
            return false;
        }

        if (eventProperty.ValueKind != JsonValueKind.String)
        {
            error = "Webhook event name must be a string.";
            return false;
        }

        eventType = eventProperty.GetString()?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(eventType))
        {
            error = "Webhook event name is empty.";
            return false;
        }

        return true;
    }

    /// <summary>
    /// Optional string fields may be absent or JSON null. Non-string values are malformed.
    /// Extra unknown properties on the root object are ignored.
    /// </summary>
    private static bool TryReadOptionalString(
        JsonElement root,
        string name,
        out string? value,
        out string? error
    )
    {
        value = null;
        error = null;

        if (!root.TryGetProperty(name, out var property))
        {
            return true;
        }

        if (property.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return true;
        }

        if (property.ValueKind != JsonValueKind.String)
        {
            error = $"Webhook minimized field '{name}' must be a string or null.";
            return false;
        }

        value = property.GetString();
        return true;
    }

    private static string? NormalizeId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim();
    }
}
