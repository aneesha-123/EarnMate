using EarnMate.Application.Contracts;
using EarnMate.Domain.Entities.Payment;
using Microsoft.Extensions.Logging;

namespace EarnMate.Application.Payments;

public sealed class RazorpayWebhookEventHandler : IRazorpayWebhookEventHandler
{
    private readonly IRazorpayWebhookPayloadParser _parser;
    private readonly IPaymentAttemptRepository _attempts;
    private readonly IPaymentRepository _payments;
    private readonly IPaymentConfirmationService _confirmation;
    private readonly IPaymentProvider _provider;
    private readonly ITransferService _transfers;
    private readonly IStudentPaymentAccountService _paymentAccounts;
    private readonly ILogger<RazorpayWebhookEventHandler> _logger;

    public RazorpayWebhookEventHandler(
        IRazorpayWebhookPayloadParser parser,
        IPaymentAttemptRepository attempts,
        IPaymentRepository payments,
        IPaymentConfirmationService confirmation,
        IPaymentProvider provider,
        ITransferService transfers,
        IStudentPaymentAccountService paymentAccounts,
        ILogger<RazorpayWebhookEventHandler> logger
    )
    {
        _parser = parser;
        _attempts = attempts;
        _payments = payments;
        _confirmation = confirmation;
        _provider = provider;
        _transfers = transfers;
        _paymentAccounts = paymentAccounts;
        _logger = logger;
    }

    public Task<WebhookEventHandleResult> HandleMinimizedPayloadAsync(
        string? payloadMinimized,
        CancellationToken cancellationToken = default
    )
    {
        var parsed = _parser.ParseMinimizedPayload(payloadMinimized);
        return HandleParsedAsync(parsed, cancellationToken);
    }

    public async Task<WebhookEventHandleResult> HandleParsedAsync(
        RazorpayWebhookParseResult parseResult,
        CancellationToken cancellationToken = default
    )
    {
        if (parseResult.Status == RazorpayWebhookParseStatus.Malformed)
        {
            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.MalformedPayload,
                reason: parseResult.Error
            );
        }

        var payload = parseResult.Payload!;
        var eventType = payload.EventType;

        if (parseResult.Status == RazorpayWebhookParseStatus.ValidUnsupportedEvent)
        {
            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.UnsupportedEvent,
                eventType,
                reason: $"Unsupported Razorpay event '{eventType}'."
            );
        }

        return eventType switch
        {
            "payment.captured" => await HandlePaymentCapturedAsync(payload, cancellationToken),
            "payment.authorized" => HandlePaymentAuthorized(payload),
            "payment.failed" => HandlePaymentFailed(payload),
            "order.paid" => await HandleOrderPaidAsync(payload, cancellationToken),
            "refund.created" or "refund.processed" or "refund.failed" =>
                WebhookEventHandleResult.Create(
                    WebhookEventHandleOutcome.IgnoredNonFunding,
                    eventType,
                    reason: "Refunds are disabled."
                ),
            "transfer.processed" or "transfer.failed" or "settlement.processed" =>
                await _transfers.ApplyProviderTransferEventAsync(
                    payload.ProviderTransferId,
                    eventType,
                    cancellationToken
                ),
            "product.route.under_review"
                or "product.route.needs_clarification"
                or "product.route.activated"
                or "account.activated"
                or "account.under_review"
                or "account.needs_clarification"
                or "account.updated" =>
                await _paymentAccounts.ApplyProviderRouteAccountEventAsync(
                    payload.ProviderLinkedAccountId,
                    eventType,
                    cancellationToken
                ),
            _ => WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.UnsupportedEvent,
                eventType,
                reason: $"Unsupported Razorpay event '{eventType}'."
            ),
        };
    }

    private async Task<WebhookEventHandleResult> HandlePaymentCapturedAsync(
        RazorpayWebhookParsedPayload payload,
        CancellationToken cancellationToken
    )
    {
        if (
            string.IsNullOrWhiteSpace(payload.ProviderPaymentId)
            || string.IsNullOrWhiteSpace(payload.ProviderOrderId)
        )
        {
            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.MissingIdentifiers,
                payload.EventType,
                reason: "payment.captured requires both payment_id and order_id."
            );
        }

        var resolution = await ResolveAttemptForCaptureAsync(
            payload.ProviderPaymentId,
            payload.ProviderOrderId,
            payload.EventType,
            cancellationToken
        );
        if (resolution.Result is not null)
        {
            return resolution.Result;
        }

        var attempt = resolution.Attempt!;

        var payment = await _payments.GetByIdAsync(attempt.PaymentId, cancellationToken);
        if (payment is null)
        {
            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.PaymentNotFound,
                payload.EventType,
                paymentId: attempt.PaymentId,
                attemptId: attempt.Id,
                reason: "PaymentAttempt maps to a missing EarnMate Payment."
            );
        }

        if (attempt.PaymentId != payment.Id)
        {
            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.ConfirmationConflict,
                payload.EventType,
                paymentId: attempt.PaymentId,
                attemptId: attempt.Id,
                reason: "PaymentAttempt does not belong to the resolved Payment."
            );
        }

        return await ConfirmCaptureAsync(
            attempt,
            payload.ProviderPaymentId,
            payload.ProviderOrderId,
            payload.EventType,
            cancellationToken
        );
    }

    private WebhookEventHandleResult HandlePaymentAuthorized(RazorpayWebhookParsedPayload payload)
    {
        _logger.LogInformation(
            "Ignoring payment.authorized webhook (non-funding). HasProviderPaymentId={HasPaymentId}",
            !string.IsNullOrWhiteSpace(payload.ProviderPaymentId)
        );

        return WebhookEventHandleResult.Create(
            WebhookEventHandleOutcome.IgnoredNonFunding,
            payload.EventType,
            reason: "payment.authorized does not fund Payment or mark PaymentAttempt Succeeded."
        );
    }

    private WebhookEventHandleResult HandlePaymentFailed(RazorpayWebhookParsedPayload payload)
    {
        // No safe failure transition without ordering/provider evidence.
        // Never downgrade Funded/Succeeded; do not mutate attempt status in this step.
        _logger.LogInformation(
            "Ignoring payment.failed webhook (no EarnMate status mutation). HasProviderPaymentId={HasPaymentId}",
            !string.IsNullOrWhiteSpace(payload.ProviderPaymentId)
        );

        return WebhookEventHandleResult.Create(
            WebhookEventHandleOutcome.IgnoredNonFunding,
            payload.EventType,
            reason: "payment.failed does not mutate Payment or PaymentAttempt; Funded/Succeeded are never downgraded."
        );
    }

    private async Task<WebhookEventHandleResult> HandleOrderPaidAsync(
        RazorpayWebhookParsedPayload payload,
        CancellationToken cancellationToken
    )
    {
        // entity_id is order-scoped only — never copy into ProviderPaymentId.
        // IPaymentProvider exposes FetchPaymentAsync only; no FetchOrder / payments-for-order.
        if (string.IsNullOrWhiteSpace(payload.ProviderPaymentId))
        {
            _logger.LogInformation(
                "order.paid requires order payment resolution; entity_id is not used as payment id."
            );

            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.RequiresOrderPaymentResolution,
                payload.EventType,
                reason: "order.paid has no payment_id; IPaymentProvider cannot resolve order payments. entity_id is never treated as a payment id."
            );
        }

        if (string.IsNullOrWhiteSpace(payload.ProviderOrderId))
        {
            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.MissingIdentifiers,
                payload.EventType,
                reason: "order.paid requires order_id when payment_id is present."
            );
        }

        // Real pay_ id present in minimized payload — resolve attempt and confirm via shared service.
        var resolution = await ResolveAttemptForCaptureAsync(
            payload.ProviderPaymentId,
            payload.ProviderOrderId,
            payload.EventType,
            cancellationToken
        );
        if (resolution.Result is not null)
        {
            return resolution.Result;
        }

        var attempt = resolution.Attempt!;
        var payment = await _payments.GetByIdAsync(attempt.PaymentId, cancellationToken);
        if (payment is null)
        {
            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.PaymentNotFound,
                payload.EventType,
                paymentId: attempt.PaymentId,
                attemptId: attempt.Id,
                reason: "PaymentAttempt maps to a missing EarnMate Payment."
            );
        }

        return await ConfirmCaptureAsync(
            attempt,
            payload.ProviderPaymentId,
            payload.ProviderOrderId,
            payload.EventType,
            cancellationToken
        );
    }

    private async Task<(
        PaymentAttempt? Attempt,
        WebhookEventHandleResult? Result
    )> ResolveAttemptForCaptureAsync(
        string providerPaymentId,
        string providerOrderId,
        string eventType,
        CancellationToken cancellationToken
    )
    {
        PaymentAttempt? byPayment = await _attempts.GetByProviderPaymentIdAsync(
            _provider.ProviderName,
            providerPaymentId,
            cancellationToken
        );
        PaymentAttempt? byOrder = await _attempts.GetByProviderOrderIdAsync(
            _provider.ProviderName,
            providerOrderId,
            cancellationToken
        );

        if (byPayment is null && byOrder is null)
        {
            return (
                null,
                WebhookEventHandleResult.Create(
                    WebhookEventHandleOutcome.AttemptNotFound,
                    eventType,
                    reason: "No PaymentAttempt matches the Razorpay payment or order id."
                )
            );
        }

        if (byPayment is not null && byOrder is not null && byPayment.Id != byOrder.Id)
        {
            return (
                null,
                WebhookEventHandleResult.Create(
                    WebhookEventHandleOutcome.ConfirmationConflict,
                    eventType,
                    reason: "Razorpay payment_id and order_id map to different PaymentAttempts."
                )
            );
        }

        var attempt = byPayment ?? byOrder!;

        if (
            !string.IsNullOrWhiteSpace(attempt.ProviderOrderId)
            && !string.Equals(attempt.ProviderOrderId, providerOrderId, StringComparison.Ordinal)
        )
        {
            return (
                null,
                WebhookEventHandleResult.Create(
                    WebhookEventHandleOutcome.ConfirmationConflict,
                    eventType,
                    paymentId: attempt.PaymentId,
                    attemptId: attempt.Id,
                    reason: "Attempt ProviderOrderId does not match webhook order_id."
                )
            );
        }

        if (
            !string.IsNullOrWhiteSpace(attempt.ProviderPaymentId)
            && !string.Equals(
                attempt.ProviderPaymentId,
                providerPaymentId,
                StringComparison.Ordinal
            )
        )
        {
            return (
                null,
                WebhookEventHandleResult.Create(
                    WebhookEventHandleOutcome.ConfirmationConflict,
                    eventType,
                    paymentId: attempt.PaymentId,
                    attemptId: attempt.Id,
                    reason: "Attempt ProviderPaymentId does not match webhook payment_id."
                )
            );
        }

        if (
            !string.Equals(
                attempt.Provider,
                _provider.ProviderName,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return (
                null,
                WebhookEventHandleResult.Create(
                    WebhookEventHandleOutcome.ConfirmationConflict,
                    eventType,
                    paymentId: attempt.PaymentId,
                    attemptId: attempt.Id,
                    reason: "PaymentAttempt provider is not Razorpay."
                )
            );
        }

        return (attempt, null);
    }

    private async Task<WebhookEventHandleResult> ConfirmCaptureAsync(
        PaymentAttempt attempt,
        string providerPaymentId,
        string providerOrderId,
        string eventType,
        CancellationToken cancellationToken
    )
    {
        var confirm = await _confirmation.ConfirmCapturedPaymentAsync(
            new ConfirmCapturedPaymentCommand
            {
                PaymentId = attempt.PaymentId,
                PaymentAttemptId = attempt.Id,
                ProviderPaymentId = providerPaymentId,
                ProviderOrderId = providerOrderId,
            },
            cancellationToken
        );

        if (confirm.Succeeded)
        {
            _logger.LogInformation(
                "Webhook capture confirmed. EventType {EventType} PaymentId {PaymentId} AttemptId {AttemptId}",
                eventType,
                attempt.PaymentId,
                attempt.Id
            );

            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.ConfirmationSucceeded,
                eventType,
                attempt.PaymentId,
                attempt.Id,
                reason: "Capture confirmed via shared confirmation service."
            );
        }

        if (confirm.Conflict)
        {
            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.ConfirmationConflict,
                eventType,
                attempt.PaymentId,
                attempt.Id,
                reason: confirm.Error ?? "Confirmation conflict."
            );
        }

        if (confirm.NotFound)
        {
            return WebhookEventHandleResult.Create(
                WebhookEventHandleOutcome.PaymentNotFound,
                eventType,
                attempt.PaymentId,
                attempt.Id,
                reason: confirm.Error ?? "Payment was not found during confirmation."
            );
        }

        // PaymentOperationResult has no retryable flag — map Fail to ConfirmationRejected.
        return WebhookEventHandleResult.Create(
            WebhookEventHandleOutcome.ConfirmationRejected,
            eventType,
            attempt.PaymentId,
            attempt.Id,
            reason: confirm.Error ?? "Confirmation rejected."
        );
    }
}
