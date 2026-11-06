using EarnMate.Application.Contracts;
using EarnMate.Domain.Entities.Auth;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using static Org.BouncyCastle.Crypto.Engines.SM2Engine;

namespace EarnMate.Infrastructure.Repositories;

public class PasswordResetRepository : IPasswordResetRepository
{
    private readonly EarnMateDbContext _db;

    public PasswordResetRepository(EarnMateDbContext db)
    {
        _db = db;
    }
    //an older code or reset token cannot be used again.
    public async Task InvalidateActiveForUserAsync(
        int userId,
        CancellationToken cancellationToken = default
    )
    {
        var active = await _db
            .PasswordResets.Where(reset =>
                reset.UserId == userId && reset.UsedAt == null && reset.ExpiresAt > DateTime.UtcNow
            )
            .ToListAsync(cancellationToken);

        foreach (var reset in active)
        {
            reset.UsedAt = DateTime.UtcNow;
        }
    }

    public Task AddAsync(PasswordReset reset, CancellationToken cancellationToken = default)
    {
        _db.PasswordResets.Add(reset);
        return Task.CompletedTask;
    }

    public Task<PasswordReset?> GetLatestActiveForUserAsync(
        int userId,
        CancellationToken cancellationToken = default
    )
    {
        return _db
            .PasswordResets.Where(reset =>
                reset.UserId == userId && reset.UsedAt == null && reset.ExpiresAt > DateTime.UtcNow
            )
            .OrderByDescending(reset => reset.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<PasswordReset?> GetLatestForUserAsync(
        int userId,
        CancellationToken cancellationToken = default
    )
    {
        return _db
            .PasswordResets.Where(reset => reset.UserId == userId)
            .OrderByDescending(reset => reset.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<PasswordReset?> GetByResetTokenHashAsync(
        string resetTokenHash,
        CancellationToken cancellationToken = default
    )
    {
        return _db.PasswordResets.FirstOrDefaultAsync(
            reset =>
                reset.ResetTokenHash == resetTokenHash
                && reset.CodeVerified
                && reset.UsedAt == null
                && reset.ExpiresAt > DateTime.UtcNow,
            cancellationToken
        );
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return _db.SaveChangesAsync(cancellationToken);
    }
}
