using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Application.Contracts;

public interface IRefundRepository : IRepository<Refund>
{
    Task<IReadOnlyList<Refund>> ListByPaymentIdAsync(
        int paymentId,
        CancellationToken cancellationToken = default
    );

    /// <summary>UPDLOCK, HOLDLOCK list for refund reservation math. Requires ambient transaction.</summary>
    Task<IReadOnlyList<Refund>> ListByPaymentIdForUpdateAsync(
        int paymentId,
        CancellationToken cancellationToken = default
    );

    Task<Refund?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default
    );

    Task<Refund?> GetByProviderRefundIdAsync(
        string provider,
        string providerRefundId,
        CancellationToken cancellationToken = default
    );

    Task<Refund?> GetTrackedByIdAsync(int refundId, CancellationToken cancellationToken = default);

    Task<Refund?> GetTrackedByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default
    );
}
