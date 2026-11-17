using EarnMate.Application.Payments;
using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Application.Contracts;

public interface IPaymentWebhookEventRepository : IRepository<PaymentWebhookEvent>
{
    Task<PaymentWebhookEvent?> GetByProviderEventIdAsync(
        string provider,
        string providerEventId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Atomically claims an event for processing (Received, eligible Failed, or expired/null Processing lease).
    /// Uses <see cref="WebhookProcessingRetryPolicy.MaxAttempts"/> as the authoritative attempt ceiling.
    /// Returns null when not claimed.
    /// </summary>
    Task<WebhookClaimResult?> TryClaimAsync(
        int eventId,
        int leaseMinutes,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Read-only, advisory discovery of event IDs that currently match <see cref="TryClaimAsync"/> eligibility.
    /// Does not claim, mutate status, assign ClaimToken, or extend leases.
    /// A returned ID may become ineligible before processing; callers must still
    /// invoke claim/process ownership via <see cref="TryClaimAsync"/> / processor.
    /// Does not run exhaustion recovery — call <see cref="TryMarkExhaustedEventsAsync"/> separately.
    /// </summary>
    /// <param name="batchSize">Requested upper bound; clamped to a safe positive maximum.</param>
    Task<IReadOnlyList<int>> GetProcessableEventIdsAsync(
        int batchSize,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Processing → Processed when ClaimToken matches and lease is still valid.
    /// </summary>
    Task<WebhookLeaseUpdateResult> TryCompleteAsync(
        int eventId,
        Guid claimToken,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Processing → Failed with retry gate. Rejected when ProcessingAttempts has reached the policy maximum
    /// (fifth attempt must use <see cref="TryMarkPermanentFailureAsync"/>).
    /// </summary>
    Task<WebhookLeaseUpdateResult> TryMarkRetryableFailureAsync(
        int eventId,
        Guid claimToken,
        string failureReason,
        int delayMinutes,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Processing → Ignored (terminal). Clears lease ownership fields.
    /// </summary>
    Task<WebhookLeaseUpdateResult> TryMarkPermanentFailureAsync(
        int eventId,
        Guid claimToken,
        string failureReason,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Transitions exhausted events (ProcessingAttempts ≥ max) that are no longer actively leased
    /// from Processing/Failed → Ignored. Idempotent. Does not touch active leases.
    /// When <paramref name="eventId"/> is set, only that row is considered.
    /// </summary>
    Task<WebhookExhaustionRecoveryResult> TryMarkExhaustedEventsAsync(
        int? eventId = null,
        CancellationToken cancellationToken = default
    );
}
