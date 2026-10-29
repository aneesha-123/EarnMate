using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Employers;

public interface IEmployerService
{
    Task<EmployerProfileResponse?> GetMyProfileAsync(
        int userId,
        CancellationToken cancellationToken = default
    );
}
