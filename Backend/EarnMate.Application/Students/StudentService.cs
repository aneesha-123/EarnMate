using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Students;

public class StudentService : IStudentService
{
    private readonly IStudentProfileRepository _profiles;

    public StudentService(IStudentProfileRepository profiles)
    {
        _profiles = profiles;
    }

    public Task<StudentProfileResponse?> GetMyProfileAsync(
        int userId,
        CancellationToken cancellationToken = default
    )
    {
        return _profiles.GetByUserIdAsync(userId, cancellationToken);
    }
}
