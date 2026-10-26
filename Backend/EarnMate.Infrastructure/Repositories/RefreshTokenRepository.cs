using EarnMate.Application.Contracts;
using EarnMate.Domain.Entities.Auth;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Repositories;

public class RefreshTokenRepository : Repository<RefreshToken>, IRefreshTokenRepository
{
    public RefreshTokenRepository(EarnMateDbContext db)
        : base(db) { }

    public Task<RefreshToken?> GetActiveByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default
    )
    {
        return Set.Include(token => token.User)
                .ThenInclude(user => user.Role)
            .FirstOrDefaultAsync(
                token =>
                    token.TokenHash == tokenHash
                    && token.RevokedAt == null
                    && token.ExpiresAt > DateTime.UtcNow,
                cancellationToken
            );
    }

    public async Task RevokeActiveForUserAsync(
        int userId,
        CancellationToken cancellationToken = default
    )
    {
        var active = await Set.Where(token => token.UserId == userId && token.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in active)
        {
            token.RevokedAt = DateTime.UtcNow;
        }
    }
}
