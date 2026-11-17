using EarnMate.Application.Contracts;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Repositories;

public class PaymentAttemptRepository : Repository<PaymentAttempt>, IPaymentAttemptRepository
{
    public PaymentAttemptRepository(EarnMateDbContext db)
        : base(db) { }

    public async Task<IReadOnlyList<PaymentAttempt>> ListByPaymentIdAsync(
        int paymentId,
        CancellationToken cancellationToken = default
    )
    {
        return await Set.AsNoTracking()
            .Where(attempt => attempt.PaymentId == paymentId)
            .OrderBy(attempt => attempt.AttemptNumber)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> AnyByPaymentIdAsync(
        int paymentId,
        CancellationToken cancellationToken = default
    )
    {
        return Set.AsNoTracking()
            .AnyAsync(attempt => attempt.PaymentId == paymentId, cancellationToken);
    }

    public Task<PaymentAttempt?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default
    )
    {
        return Set.AsNoTracking()
            .FirstOrDefaultAsync(
                attempt => attempt.IdempotencyKey == idempotencyKey,
                cancellationToken
            );
    }

    public Task<PaymentAttempt?> GetByProviderPaymentIdAsync(
        string provider,
        string providerPaymentId,
        CancellationToken cancellationToken = default
    )
    {
        return Set.AsNoTracking()
            .FirstOrDefaultAsync(
                attempt =>
                    attempt.Provider == provider
                    && attempt.ProviderPaymentId == providerPaymentId,
                cancellationToken
            );
    }

    public Task<PaymentAttempt?> GetByProviderOrderIdAsync(
        string provider,
        string providerOrderId,
        CancellationToken cancellationToken = default
    )
    {
        return Set.AsNoTracking()
            .Where(attempt =>
                attempt.Provider == provider && attempt.ProviderOrderId == providerOrderId
            )
            .OrderByDescending(attempt => attempt.AttemptNumber)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<PaymentAttempt?> GetTrackedByPaymentIdAndProviderOrderIdAsync(
        int paymentId,
        string providerOrderId,
        CancellationToken cancellationToken = default
    )
    {
        return Set.Where(attempt =>
                attempt.PaymentId == paymentId && attempt.ProviderOrderId == providerOrderId
            )
            .OrderByDescending(attempt => attempt.AttemptNumber)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
