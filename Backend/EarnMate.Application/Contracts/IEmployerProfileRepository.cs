using EarnMate.Domain.Entities.Employer;

namespace EarnMate.Application.Contracts;

public interface IEmployerProfileRepository : IRepository<EmployerProfile>
{
    Task<bool> BusinessCategoryExistsAsync(
        int categoryId,
        CancellationToken cancellationToken = default
    );
    Task<bool> HubExistsAsync(int hubId, CancellationToken cancellationToken = default);
    Task<bool> PanExistsAsync(string panNumber, CancellationToken cancellationToken = default);
}
