using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Employer;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Repositories;

public class EmployerProfileRepository : Repository<EmployerProfile>, IEmployerProfileRepository
{
    public EmployerProfileRepository(EarnMateDbContext db)
        : base(db) { }

    public Task<bool> BusinessCategoryExistsAsync(
        int categoryId,
        CancellationToken cancellationToken = default
    )
    {
        return Db.BusinessCategories.AnyAsync(
            category => category.Id == categoryId,
            cancellationToken
        );
    }

    public Task<bool> HubExistsAsync(int hubId, CancellationToken cancellationToken = default)
    {
        return Db.Hubs.AnyAsync(hub => hub.Id == hubId, cancellationToken);
    }

    public Task<bool> PanExistsAsync(
        string panNumber,
        CancellationToken cancellationToken = default
    )
    {
        return Set.AnyAsync(profile => profile.PanNumber == panNumber, cancellationToken);
    }

    public Task<bool> PanTakenByOtherAsync(
        string panNumber,
        int userId,
        CancellationToken cancellationToken = default
    )
    {
        return Set.AnyAsync(
            profile => profile.PanNumber == panNumber && profile.UserId != userId,
            cancellationToken
        );
    }

    public Task<EmployerProfileResponse?> GetByUserIdAsync(
        int userId,
        CancellationToken cancellationToken = default
    )
    {
        return (
            from profile in Db.EmployerProfiles
            join user in Db.Users on profile.UserId equals user.Id
            join category in Db.BusinessCategories on profile.BusinessCategoryId equals category.Id
            join hub in Db.Hubs on profile.HubId equals hub.Id
            where profile.UserId == userId
            select new EmployerProfileResponse
            {
                BusinessName = profile.BusinessName,
                OwnerName = profile.OwnerName,
                Email = user.Email,
                Phone = user.PhoneE164,
                BusinessCategoryId = profile.BusinessCategoryId,
                CategoryName = category.Name,
                HubId = profile.HubId,
                HubName = hub.Name,
                PanNumber = profile.PanNumber,
            }
        ).FirstOrDefaultAsync(cancellationToken);
    }
}
