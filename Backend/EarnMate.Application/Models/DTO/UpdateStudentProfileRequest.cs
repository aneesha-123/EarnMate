namespace EarnMate.Application.Models.DTO;

public class UpdateStudentProfileRequest
{
    public string FullName { get; set; } = string.Empty;
    public int CollegeId { get; set; }
    public int CourseId { get; set; }
    public int SemesterId { get; set; }
}

public class UpdateStudentProfileResult
{
    public bool Succeeded { get; init; }
    public string? Error { get; init; }
    public StudentProfileResponse? Profile { get; init; }
}
