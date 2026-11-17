using EarnMate.Application.Contracts;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Repositories;

public class TransferRepository : Repository<Transfer>, ITransferRepository
{
    public TransferRepository(EarnMateDbContext db)
        : base(db) { }

    public async Task<IReadOnlyList<Transfer>> ListByPaymentIdAsync(
        int paymentId,
        CancellationToken cancellationToken = default
    )
    {
        return await Set.AsNoTracking()
            .Where(transfer => transfer.PaymentId == paymentId)
            .OrderBy(transfer => transfer.AttemptNumber)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Transfer>> ListByPaymentIdForUpdateAsync(
        int paymentId,
        CancellationToken cancellationToken = default
    )
    {
        return await Set
            .FromSqlInterpolated(
                $"""
                SELECT *
                FROM dbo.Transfer WITH (UPDLOCK, HOLDLOCK, ROWLOCK)
                WHERE PaymentId = {paymentId}
                """
            )
            .AsNoTracking()
            .OrderBy(transfer => transfer.AttemptNumber)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Transfer>> ListByStudentUserIdAsync(
        int studentUserId,
        CancellationToken cancellationToken = default
    )
    {
        return await (
            from transfer in Set.AsNoTracking()
            join account in Db.Set<StudentPaymentAccount>().AsNoTracking()
                on transfer.StudentPaymentAccountId equals account.Id
            where account.StudentUserId == studentUserId
            orderby transfer.CreatedAt descending, transfer.Id descending
            select transfer
        ).ToListAsync(cancellationToken);
    }

    public Task<Transfer?> GetTrackedByIdAsync(
        int transferId,
        CancellationToken cancellationToken = default
    ) => Set.FirstOrDefaultAsync(transfer => transfer.Id == transferId, cancellationToken);

    public Task<Transfer?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default
    )
    {
        return Set.AsNoTracking()
            .FirstOrDefaultAsync(
                transfer => transfer.IdempotencyKey == idempotencyKey,
                cancellationToken
            );
    }

    public Task<Transfer?> GetTrackedByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default
    )
    {
        return Set.FirstOrDefaultAsync(
            transfer => transfer.IdempotencyKey == idempotencyKey,
            cancellationToken
        );
    }

    public Task<Transfer?> GetByProviderTransferIdAsync(
        string provider,
        string providerTransferId,
        CancellationToken cancellationToken = default
    )
    {
        return Set.AsNoTracking()
            .FirstOrDefaultAsync(
                transfer =>
                    transfer.Provider == provider
                    && transfer.ProviderTransferId == providerTransferId,
                cancellationToken
            );
    }

    public async Task<int> GetMaxAttemptNumberAsync(
        int paymentId,
        CancellationToken cancellationToken = default
    )
    {
        var max = await Set.AsNoTracking()
            .Where(transfer => transfer.PaymentId == paymentId)
            .Select(transfer => (int?)transfer.AttemptNumber)
            .MaxAsync(cancellationToken);
        return max ?? 0;
    }
}
