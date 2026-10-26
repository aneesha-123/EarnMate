using EarnMate.Domain.Entities.Auth;

namespace EarnMate.Application.Contracts;

public interface IRefreshTokenRepository : IRepository<RefreshToken>
{
    Task<RefreshToken?> GetActiveByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default
    );
    Task RevokeActiveForUserAsync(int userId, CancellationToken cancellationToken = default);
}
