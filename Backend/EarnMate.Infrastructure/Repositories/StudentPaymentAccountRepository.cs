using EarnMate.Application.Contracts;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Repositories;

public class StudentPaymentAccountRepository
    : Repository<StudentPaymentAccount>,
        IStudentPaymentAccountRepository
{
    public StudentPaymentAccountRepository(EarnMateDbContext db)
        : base(db) { }

    public Task<StudentPaymentAccount?> GetCurrentByStudentAndProviderAsync(
        int studentUserId,
        string provider,
        CancellationToken cancellationToken = default
    )
    {
        // Tracked so callers can mutate AccountStatus / IsCurrent then SaveChangesAsync.
        return Set.FirstOrDefaultAsync(
            account =>
                account.StudentUserId == studentUserId
                && account.Provider == provider
                && account.IsCurrent,
            cancellationToken
        );
    }

    public async Task<IReadOnlyList<StudentPaymentAccount>> ListByStudentUserIdAsync(
        int studentUserId,
        CancellationToken cancellationToken = default
    )
    {
        return await Set.AsNoTracking()
            .Where(account => account.StudentUserId == studentUserId)
            .OrderByDescending(account => account.IsCurrent)
            .ThenByDescending(account => account.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public Task<StudentPaymentAccount?> GetByProviderAccountIdAsync(
        string provider,
        string providerAccountId,
        CancellationToken cancellationToken = default
    )
    {
        return Set.AsNoTracking()
            .FirstOrDefaultAsync(
                account =>
                    account.Provider == provider
                    && account.ProviderAccountId == providerAccountId,
                cancellationToken
            );
    }

    public Task<StudentPaymentAccount?> GetByProviderAccountIdForUpdateAsync(
        string provider,
        string providerAccountId,
        CancellationToken cancellationToken = default
    )
    {
        return Set.FirstOrDefaultAsync(
            account =>
                account.Provider == provider && account.ProviderAccountId == providerAccountId,
            cancellationToken
        );
    }

    public Task<StudentPaymentAccount?> GetByOnboardingReferenceIdAsync(
        string provider,
        string onboardingReferenceId,
        CancellationToken cancellationToken = default
    )
    {
        return Set.AsNoTracking()
            .FirstOrDefaultAsync(
                account =>
                    account.Provider == provider
                    && account.OnboardingReferenceId == onboardingReferenceId,
                cancellationToken
            );
    }
}
