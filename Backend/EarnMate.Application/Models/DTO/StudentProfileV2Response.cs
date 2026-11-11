namespace EarnMate.Application.Models.DTO;

/// <summary>
/// V2 student profile contract. Reuses V1 fields and adds one non-breaking extension field.
/// </summary>
public class StudentProfileV2Response
{
    public string FullName { get; init; } = string.Empty;
    public string? Email { get; init; }
    public string? Phone { get; init; }
    public int CollegeId { get; init; }
    public string CollegeName { get; init; } = string.Empty;
    public int CourseId { get; init; }
    public string CourseName { get; init; } = string.Empty;
    public int SemesterId { get; init; }
    public string SemesterName { get; init; } = string.Empty;

    /// <summary>New in API v2: whether required profile fields are populated.</summary>
    public bool IsProfileComplete { get; init; }

    public static StudentProfileV2Response From(StudentProfileResponse profile) =>
        new()
        {
            FullName = profile.FullName,
            Email = profile.Email,
            Phone = profile.Phone,
            CollegeId = profile.CollegeId,
            CollegeName = profile.CollegeName,
            CourseId = profile.CourseId,
            CourseName = profile.CourseName,
            SemesterId = profile.SemesterId,
            SemesterName = profile.SemesterName,
            IsProfileComplete =
                !string.IsNullOrWhiteSpace(profile.FullName)
                && profile.CollegeId > 0
                && profile.CourseId > 0
                && profile.SemesterId > 0,
        };
}
