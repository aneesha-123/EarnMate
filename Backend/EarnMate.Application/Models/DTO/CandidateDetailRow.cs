namespace EarnMate.Application.Models.DTO;

public class CandidateDetailRow
{
    public int Id { get; set; }
    public int StudentUserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public int CollegeId { get; set; }
    public string CollegeName { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public string SemesterName { get; set; } = string.Empty;
    public string? RoleName { get; set; }
    public string FloorStation { get; set; } = string.Empty;
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public int HourlyRateAmount { get; set; }
    public decimal? EscrowAmount { get; set; }
    public decimal RadiusKm { get; set; }
    public string? Note { get; set; }
    public string? SkillNames { get; set; }
    public string StatusName { get; set; } = string.Empty;
    public DateTime? AcceptedAt { get; set; }
    public DateTime AppliedAt { get; set; }
    public int ShiftId { get; set; }
    public string BusinessName { get; set; } = string.Empty;
    public string HubName { get; set; } = string.Empty;
}
