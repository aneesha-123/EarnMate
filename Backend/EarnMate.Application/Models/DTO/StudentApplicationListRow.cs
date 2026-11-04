namespace EarnMate.Application.Models.DTO;

public class StudentApplicationListRow
{
    public int Id { get; set; }
    public int ShiftId { get; set; }
    public string? RoleName { get; set; }
    public string BusinessName { get; set; } = string.Empty;
    public string HubName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string FloorStation { get; set; } = string.Empty;
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public int HourlyRateAmount { get; set; }
    public decimal? EscrowAmount { get; set; }
    public decimal RadiusKm { get; set; }
    public string? SkillNames { get; set; }
    public string StatusName { get; set; } = string.Empty;
    public string? Note { get; set; }
    public DateTime AppliedAt { get; set; }
    public DateTime? OfferedAt { get; set; }
    public DateTime? AcceptedAt { get; set; }
    public DateTime? HiredAt { get; set; }
    public int TotalCount { get; set; }
}
