using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Students;

public interface IStudentService
{
    Task<StudentProfileResponse?> GetMyProfileAsync(
        int userId,
        CancellationToken cancellationToken = default
    );

    /// <summary>V2 profile view built from the same V1 query — no duplicated data access.</summary>
    Task<StudentProfileV2Response?> GetMyProfileV2Async(
        int userId,
        CancellationToken cancellationToken = default
    );

    Task<UpdateStudentProfileResult> UpdateMyProfileAsync(
        int userId,
        UpdateStudentProfileRequest request,
        CancellationToken cancellationToken = default
    );
}
