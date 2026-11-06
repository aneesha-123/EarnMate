using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Students;

public interface IStudentService
{
    Task<StudentProfileResponse?> GetMyProfileAsync(
        int userId,
        CancellationToken cancellationToken = default
    );

    Task<UpdateStudentProfileResult> UpdateMyProfileAsync(
        int userId,
        UpdateStudentProfileRequest request,
        CancellationToken cancellationToken = default
    );
}
