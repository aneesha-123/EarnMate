namespace EarnMate.Application.Models.DTO;

public class CandidateListItem
{
    public int Id { get; init; }
    public int StudentUserId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public int CollegeId { get; init; }
    public string CollegeName { get; init; } = string.Empty;
    public string CourseName { get; init; } = string.Empty;
    public string SemesterName { get; init; } = string.Empty;
    public string? RoleName { get; init; }
    public DateTime StartsAt { get; init; }
    public DateTime EndsAt { get; init; }
    public int HourlyRateAmount { get; init; }
    public string? Note { get; init; }
    public string SkillNames { get; init; } = string.Empty;
    public string StatusName { get; init; } = string.Empty;
    public DateTime AppliedAt { get; init; }
    public int ShiftId { get; init; }
}
