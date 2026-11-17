using EarnMate.Application.Contracts;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Repositories;

public class RefundRepository : Repository<Refund>, IRefundRepository
{
    public RefundRepository(EarnMateDbContext db)
        : base(db) { }

    public async Task<IReadOnlyList<Refund>> ListByPaymentIdAsync(
        int paymentId,
        CancellationToken cancellationToken = default
    )
    {
        return await Set.AsNoTracking()
            .Where(refund => refund.PaymentId == paymentId)
            .OrderByDescending(refund => refund.CreatedAt)
            .ThenByDescending(refund => refund.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Refund>> ListByPaymentIdForUpdateAsync(
        int paymentId,
        CancellationToken cancellationToken = default
    )
    {
        return await Set
            .FromSqlInterpolated(
                $"""
                SELECT *
                FROM dbo.Refund WITH (UPDLOCK, HOLDLOCK, ROWLOCK)
                WHERE PaymentId = {paymentId}
                """
            )
            .AsNoTracking()
            .OrderBy(refund => refund.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<Refund?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default
    )
    {
        return Set.AsNoTracking()
            .FirstOrDefaultAsync(
                refund => refund.IdempotencyKey == idempotencyKey,
                cancellationToken
            );
    }

    public Task<Refund?> GetByProviderRefundIdAsync(
        string provider,
        string providerRefundId,
        CancellationToken cancellationToken = default
    )
    {
        return Set.AsNoTracking()
            .FirstOrDefaultAsync(
                refund =>
                    refund.Provider == provider && refund.ProviderRefundId == providerRefundId,
                cancellationToken
            );
    }

    public Task<Refund?> GetTrackedByIdAsync(
        int refundId,
        CancellationToken cancellationToken = default
    )
    {
        return Set.FirstOrDefaultAsync(refund => refund.Id == refundId, cancellationToken);
    }

    public Task<Refund?> GetTrackedByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default
    )
    {
        return Set.FirstOrDefaultAsync(
            refund => refund.IdempotencyKey == idempotencyKey,
            cancellationToken
        );
    }
}
