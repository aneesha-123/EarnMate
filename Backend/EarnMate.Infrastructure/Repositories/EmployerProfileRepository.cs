using EarnMate.Application.Contracts;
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
}
