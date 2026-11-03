namespace EarnMate.Application.Models.DTO;

public class ShiftListRow
{
    public int Id { get; set; }
    public string? RoleName { get; set; }
    public string BusinessName { get; set; } = string.Empty;
    public string HubName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string FloorStation { get; set; } = string.Empty;
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public bool IsUrgent { get; set; }
    public int HourlyRateAmount { get; set; }
    public decimal RadiusKm { get; set; }
    public decimal? EscrowAmount { get; set; }
    public string? SkillNames { get; set; }
    public bool HasApplied { get; set; }
    public int TotalCount { get; set; }
}
