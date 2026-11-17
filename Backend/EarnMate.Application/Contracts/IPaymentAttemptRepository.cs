using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Application.Contracts;

public interface IPaymentAttemptRepository : IRepository<PaymentAttempt>
{
    Task<IReadOnlyList<PaymentAttempt>> ListByPaymentIdAsync(
        int paymentId,
        CancellationToken cancellationToken = default
    );

    Task<bool> AnyByPaymentIdAsync(
        int paymentId,
        CancellationToken cancellationToken = default
    );

    Task<PaymentAttempt?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default
    );

    Task<PaymentAttempt?> GetByProviderPaymentIdAsync(
        string provider,
        string providerPaymentId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Latest attempt for a provider order id (AsNoTracking). ProviderOrderId is not unique.
    /// </summary>
    Task<PaymentAttempt?> GetByProviderOrderIdAsync(
        string provider,
        string providerOrderId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Loads the matching attempt tracked for mutation (verification updates).
    /// </summary>
    Task<PaymentAttempt?> GetTrackedByPaymentIdAndProviderOrderIdAsync(
        int paymentId,
        string providerOrderId,
        CancellationToken cancellationToken = default
    );
}
