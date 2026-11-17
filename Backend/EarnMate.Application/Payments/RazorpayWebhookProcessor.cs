using System.Diagnostics;
using EarnMate.Application.Contracts;
using EarnMate.Domain.Entities.Payment;
using Microsoft.Extensions.Logging;

namespace EarnMate.Application.Payments;

/// <summary>
/// Connects claim/lease ownership, parsing, event handling, and retry/permanent policy.
/// Lease renewal is not available on <see cref="IPaymentWebhookEventRepository"/>;
/// work must finish within <see cref="WebhookProcessingRetryPolicy.LeaseMinutes"/>.
/// Exhaustion recovery (<c>TryMarkExhaustedEventsAsync</c>) is intentionally not invoked here —
/// a future worker/maintenance job must call it separately for stuck max-attempt rows.
/// </summary>
public sealed class RazorpayWebhookProcessor : IRazorpayWebhookProcessor
{
    private readonly IPaymentWebhookEventRepository _webhooks;
    private readonly IRazorpayWebhookPayloadParser _parser;
    private readonly IRazorpayWebhookEventHandler _handler;
    private readonly ILogger<RazorpayWebhookProcessor> _logger;

    public RazorpayWebhookProcessor(
        IPaymentWebhookEventRepository webhooks,
        IRazorpayWebhookPayloadParser parser,
        IRazorpayWebhookEventHandler handler,
        ILogger<RazorpayWebhookProcessor> logger
    )
    {
        _webhooks = webhooks;
        _parser = parser;
        _handler = handler;
        _logger = logger;
    }

    public async Task<WebhookProcessingResult> ProcessEventAsync(
        int eventId,
        CancellationToken cancellationToken = default
    )
    {
        var claim = await _webhooks.TryClaimAsync(
            eventId,
            WebhookProcessingRetryPolicy.LeaseMinutes,
            cancellationToken
        );

        if (claim is null)
        {
            return WebhookProcessingResult.Create(
                WebhookProcessingOutcome.NoEventAvailable,
                eventId: eventId,
                reason: "Event was not claimed (missing, ineligible status, active lease, or attempt ceiling)."
            );
        }

        _logger.LogInformation(
            "Webhook processing started. EventId {EventId} EventType {EventType} ProcessingAttempts {ProcessingAttempts} OutcomeCategory {OutcomeCategory}",
            claim.EventId,
            claim.EventType,
            claim.ProcessingAttempts,
            "Claimed"
        );

        var started = Stopwatch.StartNew();
        try
        {
            var result = await ProcessClaimedEventAsync(claim, cancellationToken);
            _logger.LogInformation(
                "Webhook processing finished. EventId {EventId} EventType {EventType} ProcessingAttempts {ProcessingAttempts} OutcomeCategory {OutcomeCategory} DurationMs {DurationMs}",
                claim.EventId,
                result.EventType ?? claim.EventType,
                claim.ProcessingAttempts,
                result.Outcome.ToString(),
                started.ElapsedMilliseconds
            );
            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Lease is not released by cancellation — it expires at LockedUntil.
            _logger.LogWarning(
                "Webhook processing cancelled by caller. EventId {EventId} EventType {EventType} ProcessingAttempts {ProcessingAttempts} OutcomeCategory {OutcomeCategory} DurationMs {DurationMs}",
                claim.EventId,
                claim.EventType,
                claim.ProcessingAttempts,
                "Cancelled",
                started.ElapsedMilliseconds
            );
            throw;
        }
        catch (Exception ex)
        {
            return await HandleUnexpectedFailureAsync(claim, ex, cancellationToken);
        }
    }

    private async Task<WebhookProcessingResult> ProcessClaimedEventAsync(
        WebhookClaimResult claim,
        CancellationToken cancellationToken
    )
    {
        var row = await _webhooks.GetByIdAsync(claim.EventId, cancellationToken);
        if (row is null)
        {
            return await FinalizeOwnedAsync(
                claim,
                handlerOutcome: null,
                preferredClass: WebhookFailureClass.Permanent,
                failureReason: "Claimed webhook row could not be loaded.",
                successIgnoredReason: null,
                cancellationToken
            );
        }

        var parseResult = _parser.ParseMinimizedPayload(row.PayloadMinimized);
        if (parseResult.Status == RazorpayWebhookParseStatus.Malformed)
        {
            // Minimized payload is immutable — retrying will not repair malformed JSON.
            return await FinalizeOwnedAsync(
                claim,
                handlerOutcome: WebhookEventHandleOutcome.MalformedPayload,
                preferredClass: WebhookFailureClass.Permanent,
                failureReason: TruncateReason(
                    parseResult.Error ?? "Malformed minimized webhook payload."
                ),
                successIgnoredReason: null,
                cancellationToken
            );
        }

        var handleResult = await _handler.HandleParsedAsync(parseResult, cancellationToken);
        return await MapHandlerOutcomeAsync(claim, handleResult, cancellationToken);
    }

    private async Task<WebhookProcessingResult> MapHandlerOutcomeAsync(
        WebhookClaimResult claim,
        WebhookEventHandleResult handleResult,
        CancellationToken cancellationToken
    )
    {
        switch (handleResult.Outcome)
        {
            case WebhookEventHandleOutcome.ConfirmationSucceeded:
            case WebhookEventHandleOutcome.RefundApplied:
            case WebhookEventHandleOutcome.TransferApplied:
            case WebhookEventHandleOutcome.RouteAccountApplied:
            {
                var complete = await _webhooks.TryCompleteAsync(
                    claim.EventId,
                    claim.ClaimToken,
                    cancellationToken
                );
                if (!complete.Succeeded)
                {
                    return LeaseLost(
                        claim,
                        handleResult.EventType,
                        handleResult.Outcome,
                        "Completion rejected; lease ownership lost."
                    );
                }

                _logger.LogInformation(
                    "Webhook processing completed. EventId {EventId} EventType {EventType} ProcessingAttempts {ProcessingAttempts} OutcomeCategory {OutcomeCategory}",
                    claim.EventId,
                    handleResult.EventType ?? claim.EventType,
                    claim.ProcessingAttempts,
                    nameof(WebhookProcessingOutcome.CompletedProcessed)
                );

                return WebhookProcessingResult.Create(
                    WebhookProcessingOutcome.CompletedProcessed,
                    claim.EventId,
                    handleResult.EventType ?? claim.EventType,
                    claim.ProcessingAttempts,
                    handleResult.Outcome,
                    handleResult.Reason
                );
            }

            case WebhookEventHandleOutcome.IgnoredNonFunding:
            case WebhookEventHandleOutcome.UnsupportedEvent:
                // Valid deliveries that must not fund — terminal Ignored (not Processed).
                return await MarkIgnoredAsync(
                    claim,
                    handleResult,
                    handleResult.Reason
                        ?? $"Non-funding webhook outcome: {handleResult.Outcome}.",
                    cancellationToken
                );

            case WebhookEventHandleOutcome.MalformedPayload:
                return await FinalizeOwnedAsync(
                    claim,
                    handleResult.Outcome,
                    WebhookFailureClass.Permanent,
                    TruncateReason(handleResult.Reason ?? "Malformed minimized webhook payload."),
                    successIgnoredReason: null,
                    cancellationToken
                );

            case WebhookEventHandleOutcome.MissingIdentifiers:
                // PayloadMinimized is fixed at ingress; missing ids will not appear on retry.
                return await FinalizeOwnedAsync(
                    claim,
                    handleResult.Outcome,
                    WebhookFailureClass.Permanent,
                    TruncateReason(handleResult.Reason ?? "Required provider identifiers are missing."),
                    successIgnoredReason: null,
                    cancellationToken
                );

            case WebhookEventHandleOutcome.RequiresOrderPaymentResolution:
                // No FetchOrder API; same minimized payload cannot grow a payment_id.
                // Funding (if any) must come from a later payment.captured delivery.
                return await MarkIgnoredAsync(
                    claim,
                    handleResult,
                    handleResult.Reason
                        ?? "order.paid requires payment resolution; marked Ignored.",
                    cancellationToken
                );

            case WebhookEventHandleOutcome.AttemptNotFound:
            case WebhookEventHandleOutcome.PaymentNotFound:
            case WebhookEventHandleOutcome.RefundNotFound:
            case WebhookEventHandleOutcome.TransferNotFound:
            case WebhookEventHandleOutcome.RouteAccountNotFound:
                // payment.captured may arrive before EarnMate checkout state is visible — retry.
                return await FinalizeOwnedAsync(
                    claim,
                    handleResult.Outcome,
                    WebhookFailureClass.Retryable,
                    TruncateReason(
                        handleResult.Reason
                            ?? "Mapped payment/attempt not found; retrying for eventual consistency."
                    ),
                    successIgnoredReason: null,
                    cancellationToken
                );

            case WebhookEventHandleOutcome.ConfirmationConflict:
                // Permanent business conflict (wrong pay id / uniqueness) — do not retry blindly.
                return await FinalizeOwnedAsync(
                    claim,
                    handleResult.Outcome,
                    WebhookFailureClass.Permanent,
                    TruncateReason(handleResult.Reason ?? "Confirmation conflict."),
                    successIgnoredReason: null,
                    cancellationToken
                );

            case WebhookEventHandleOutcome.ConfirmationRejected:
                // Amount/currency/not-captured/eligibility — may clear with provider lag; retry until ceiling.
                return await FinalizeOwnedAsync(
                    claim,
                    handleResult.Outcome,
                    WebhookFailureClass.Retryable,
                    TruncateReason(handleResult.Reason ?? "Confirmation rejected."),
                    successIgnoredReason: null,
                    cancellationToken
                );

            default:
                return await FinalizeOwnedAsync(
                    claim,
                    handleResult.Outcome,
                    WebhookFailureClass.Permanent,
                    TruncateReason($"Unhandled handler outcome: {handleResult.Outcome}."),
                    successIgnoredReason: null,
                    cancellationToken
                );
        }
    }

    private async Task<WebhookProcessingResult> MarkIgnoredAsync(
        WebhookClaimResult claim,
        WebhookEventHandleResult handleResult,
        string reason,
        CancellationToken cancellationToken
    )
    {
        var update = await _webhooks.TryMarkPermanentFailureAsync(
            claim.EventId,
            claim.ClaimToken,
            TruncateReason(reason),
            cancellationToken
        );

        if (!update.Succeeded)
        {
            return LeaseLost(
                claim,
                handleResult.EventType,
                handleResult.Outcome,
                "Ignored terminal update rejected; lease ownership lost."
            );
        }

        _logger.LogInformation(
            "Webhook processing ignored (non-funding). EventId {EventId} EventType {EventType} ProcessingAttempts {ProcessingAttempts} OutcomeCategory {OutcomeCategory}",
            claim.EventId,
            handleResult.EventType ?? claim.EventType,
            claim.ProcessingAttempts,
            nameof(WebhookProcessingOutcome.CompletedIgnored)
        );

        return WebhookProcessingResult.Create(
            WebhookProcessingOutcome.CompletedIgnored,
            claim.EventId,
            handleResult.EventType ?? claim.EventType,
            claim.ProcessingAttempts,
            handleResult.Outcome,
            reason
        );
    }

    /// <summary>
    /// Records failure using preferred class intersected with
    /// <see cref="WebhookProcessingRetryPolicy.ResolveFailureDisposition"/>.
    /// Attempt 5 (and RequiresPermanentFailureOnError) always become permanent.
    /// </summary>
    private async Task<WebhookProcessingResult> FinalizeOwnedAsync(
        WebhookClaimResult claim,
        WebhookEventHandleOutcome? handlerOutcome,
        WebhookFailureClass preferredClass,
        string failureReason,
        string? successIgnoredReason,
        CancellationToken cancellationToken
    )
    {
        _ = successIgnoredReason;

        var disposition = WebhookProcessingRetryPolicy.ResolveFailureDisposition(
            claim.ProcessingAttempts
        );

        var usePermanent =
            preferredClass == WebhookFailureClass.Permanent
            || disposition == WebhookFailureDisposition.Permanent
            || claim.RequiresPermanentFailureOnError;

        if (usePermanent)
        {
            var update = await _webhooks.TryMarkPermanentFailureAsync(
                claim.EventId,
                claim.ClaimToken,
                failureReason,
                cancellationToken
            );

            if (!update.Succeeded)
            {
                return LeaseLost(
                    claim,
                    claim.EventType,
                    handlerOutcome,
                    "Permanent failure update rejected; lease ownership lost."
                );
            }

            _logger.LogWarning(
                "Webhook processing permanently failed. EventId {EventId} EventType {EventType} ProcessingAttempts {ProcessingAttempts} OutcomeCategory {OutcomeCategory}",
                claim.EventId,
                claim.EventType,
                claim.ProcessingAttempts,
                nameof(WebhookProcessingOutcome.FailedPermanent)
            );

            return WebhookProcessingResult.Create(
                WebhookProcessingOutcome.FailedPermanent,
                claim.EventId,
                claim.EventType,
                claim.ProcessingAttempts,
                handlerOutcome,
                failureReason
            );
        }

        var delayMinutes = WebhookProcessingRetryPolicy.GetRetryDelayMinutes(
            claim.ProcessingAttempts
        );
        if (delayMinutes is null)
        {
            // Policy says terminal — should have been caught above; be defensive.
            var update = await _webhooks.TryMarkPermanentFailureAsync(
                claim.EventId,
                claim.ClaimToken,
                failureReason,
                cancellationToken
            );
            if (!update.Succeeded)
            {
                return LeaseLost(
                    claim,
                    claim.EventType,
                    handlerOutcome,
                    "Permanent failure update rejected; lease ownership lost."
                );
            }

            return WebhookProcessingResult.Create(
                WebhookProcessingOutcome.FailedPermanent,
                claim.EventId,
                claim.EventType,
                claim.ProcessingAttempts,
                handlerOutcome,
                failureReason
            );
        }

        var retryUpdate = await _webhooks.TryMarkRetryableFailureAsync(
            claim.EventId,
            claim.ClaimToken,
            failureReason,
            delayMinutes.Value,
            cancellationToken
        );

        if (!retryUpdate.Succeeded)
        {
            return LeaseLost(
                claim,
                claim.EventType,
                handlerOutcome,
                "Retryable failure update rejected; lease ownership lost."
            );
        }

        _logger.LogWarning(
            "Webhook processing retry scheduled. EventId {EventId} EventType {EventType} ProcessingAttempts {ProcessingAttempts} OutcomeCategory {OutcomeCategory}",
            claim.EventId,
            claim.EventType,
            claim.ProcessingAttempts,
            nameof(WebhookProcessingOutcome.FailedRetryScheduled)
        );

        return WebhookProcessingResult.Create(
            WebhookProcessingOutcome.FailedRetryScheduled,
            claim.EventId,
            claim.EventType,
            claim.ProcessingAttempts,
            handlerOutcome,
            failureReason
        );
    }

    private async Task<WebhookProcessingResult> HandleUnexpectedFailureAsync(
        WebhookClaimResult claim,
        Exception exception,
        CancellationToken cancellationToken
    )
    {
        _logger.LogError(
            exception,
            "Unexpected webhook processing failure. EventId {EventId} EventType {EventType} ProcessingAttempts {ProcessingAttempts} OutcomeCategory {OutcomeCategory}",
            claim.EventId,
            claim.EventType,
            claim.ProcessingAttempts,
            "UnexpectedException"
        );

        try
        {
            return await FinalizeOwnedAsync(
                claim,
                handlerOutcome: null,
                preferredClass: WebhookFailureClass.Retryable,
                failureReason: TruncateReason(
                    $"Unexpected processing error: {exception.GetType().Name}."
                ),
                successIgnoredReason: null,
                cancellationToken
            );
        }
        catch (Exception recordEx)
        {
            _logger.LogError(
                recordEx,
                "Failed to record webhook failure after unexpected error. EventId {EventId} ProcessingAttempts {ProcessingAttempts} OutcomeCategory {OutcomeCategory}",
                claim.EventId,
                claim.ProcessingAttempts,
                "FailureRecordingFailed"
            );
            throw new AggregateException(
                "Webhook processing failed and recording the failure also failed.",
                exception,
                recordEx
            );
        }
    }

    private WebhookProcessingResult LeaseLost(
        WebhookClaimResult claim,
        string? eventType,
        WebhookEventHandleOutcome? handlerOutcome,
        string reason
    )
    {
        _logger.LogWarning(
            "Webhook lease lost. EventId {EventId} EventType {EventType} ProcessingAttempts {ProcessingAttempts} OutcomeCategory {OutcomeCategory}",
            claim.EventId,
            eventType ?? claim.EventType,
            claim.ProcessingAttempts,
            nameof(WebhookProcessingOutcome.LeaseLost)
        );

        return WebhookProcessingResult.Create(
            WebhookProcessingOutcome.LeaseLost,
            claim.EventId,
            eventType ?? claim.EventType,
            claim.ProcessingAttempts,
            handlerOutcome,
            reason
        );
    }

    private static string TruncateReason(string reason)
    {
        const int max = 1000;
        if (string.IsNullOrEmpty(reason) || reason.Length <= max)
        {
            return reason;
        }

        return reason[..max];
    }
}
