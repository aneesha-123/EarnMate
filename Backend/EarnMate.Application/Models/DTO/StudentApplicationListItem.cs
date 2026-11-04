namespace EarnMate.Application.Models.DTO;

public class StudentApplicationListItem
{
    public int Id { get; init; }
    public int ShiftId { get; init; }
    public string? RoleName { get; init; }
    public string BusinessName { get; init; } = string.Empty;
    public string HubName { get; init; } = string.Empty;
    public string CategoryName { get; init; } = string.Empty;
    public string FloorStation { get; init; } = string.Empty;
    public DateTime StartsAt { get; init; }
    public DateTime EndsAt { get; init; }
    public int HourlyRateAmount { get; init; }
    public decimal? EscrowAmount { get; init; }
    public decimal RadiusKm { get; init; }
    public string SkillNames { get; init; } = string.Empty;
    public string StatusName { get; init; } = string.Empty;
    public string? Note { get; init; }
    public DateTime AppliedAt { get; init; }
    public DateTime? OfferedAt { get; init; }
    public DateTime? AcceptedAt { get; init; }
    public DateTime? HiredAt { get; init; }
}
