using EarnMate.Domain.Entities.Auth;

namespace EarnMate.Application.Contracts;

public interface IPasswordResetRepository
{
    Task InvalidateActiveForUserAsync(int userId, CancellationToken cancellationToken = default);

    Task AddAsync(PasswordReset reset, CancellationToken cancellationToken = default);

    Task<PasswordReset?> GetLatestActiveForUserAsync(
        int userId,
        CancellationToken cancellationToken = default
    );

    Task<PasswordReset?> GetLatestForUserAsync(
        int userId,
        CancellationToken cancellationToken = default
    );

    Task<PasswordReset?> GetByResetTokenHashAsync(
        string resetTokenHash,
        CancellationToken cancellationToken = default
    );

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
