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

    public async Task<StudentProfileV2Response?> GetMyProfileV2Async(
        int userId,
        CancellationToken cancellationToken = default
    )
    {
        var profile = await GetMyProfileAsync(userId, cancellationToken);
        return profile is null ? null : StudentProfileV2Response.From(profile);
    }

    public async Task<UpdateStudentProfileResult> UpdateMyProfileAsync(
        int userId,
        UpdateStudentProfileRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var profile = await _profiles.GetByIdAsync(userId, cancellationToken);
        if (profile is null)
        {
            return Failed("Student profile was not found.");
        }

        if (!await _profiles.CollegeExistAsync(request.CollegeId, cancellationToken))
        {
            return Failed("Select a college.");
        }

        if (!await _profiles.CourseExistAsync(request.CourseId, cancellationToken))
        {
            return Failed("Select a course.");
        }

        if (!await _profiles.SemesterExistsAsync(request.SemesterId, cancellationToken))
        {
            return Failed("Select a semester.");
        }

        profile.FullName = request.FullName.Trim();
        profile.CollegeId = request.CollegeId;
        profile.CourseId = request.CourseId;
        profile.SemesterId = request.SemesterId;

        await _profiles.UpdateAsync(profile, cancellationToken);
        await _profiles.SaveChangesAsync(cancellationToken);

        return new UpdateStudentProfileResult
        {
            Succeeded = true,
            Profile = await _profiles.GetByUserIdAsync(userId, cancellationToken),
        };
    }

    private static UpdateStudentProfileResult Failed(string error) =>
        new() { Succeeded = false, Error = error };
}
