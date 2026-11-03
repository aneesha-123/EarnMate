namespace EarnMate.Application.Models.DTO;

public class ShiftListItem
{
    public int Id { get; init; }
    public string? RoleName { get; init; }
    public string BusinessName { get; init; } = string.Empty;
    public string HubName { get; init; } = string.Empty;
    public string CategoryName { get; init; } = string.Empty;
    public string FloorStation { get; init; } = string.Empty;
    public DateTime StartsAt { get; init; }
    public DateTime EndsAt { get; init; }
    public bool IsUrgent { get; init; }
    public int HourlyRateAmount { get; init; }
    public decimal RadiusKm { get; init; }
    public decimal? EscrowAmount { get; init; }
    public string SkillNames { get; init; } = string.Empty;
    public bool HasApplied { get; init; }
}
