using EarnMate.Domain.Entities.Payment;

namespace EarnMate.Application.Contracts;

public interface IStudentPaymentAccountRepository : IRepository<StudentPaymentAccount>
{
    Task<StudentPaymentAccount?> GetCurrentByStudentAndProviderAsync(
        int studentUserId,
        string provider,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<StudentPaymentAccount>> ListByStudentUserIdAsync(
        int studentUserId,
        CancellationToken cancellationToken = default
    );

    Task<StudentPaymentAccount?> GetByProviderAccountIdAsync(
        string provider,
        string providerAccountId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Tracked lookup for webhook/sync updates.</summary>
    Task<StudentPaymentAccount?> GetByProviderAccountIdForUpdateAsync(
        string provider,
        string providerAccountId,
        CancellationToken cancellationToken = default
    );

    Task<StudentPaymentAccount?> GetByOnboardingReferenceIdAsync(
        string provider,
        string onboardingReferenceId,
        CancellationToken cancellationToken = default
    );
}
