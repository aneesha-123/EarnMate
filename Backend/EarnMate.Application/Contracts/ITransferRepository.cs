using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Application.Contracts;

public interface ITransferRepository : IRepository<Transfer>
{
    Task<IReadOnlyList<Transfer>> ListByPaymentIdAsync(
        int paymentId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<Transfer>> ListByPaymentIdForUpdateAsync(
        int paymentId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<Transfer>> ListByStudentUserIdAsync(
        int studentUserId,
        CancellationToken cancellationToken = default
    );

    Task<Transfer?> GetTrackedByIdAsync(
        int transferId,
        CancellationToken cancellationToken = default
    );

    Task<Transfer?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default
    );

    Task<Transfer?> GetTrackedByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default
    );

    Task<Transfer?> GetByProviderTransferIdAsync(
        string provider,
        string providerTransferId,
        CancellationToken cancellationToken = default
    );

    Task<int> GetMaxAttemptNumberAsync(
        int paymentId,
        CancellationToken cancellationToken = default
    );
}
