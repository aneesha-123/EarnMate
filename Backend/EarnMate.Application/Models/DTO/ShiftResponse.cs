namespace EarnMate.Application.Models.DTO;

public class ShiftResponse
{
    public int Id { get; init; }
    public int? ShiftRoleId { get; init; }
    public string? ShiftRoleName { get; init; }
    public string? CustomRoleName { get; init; }
    public int StudentsNeeded { get; init; }
    public string FloorStation { get; init; } = string.Empty;
    public DateTime StartsAt { get; init; }
    public DateTime EndsAt { get; init; }
    public bool IsUrgent { get; init; }
    public int HourlyRateId { get; init; }
    public int HourlyRateAmount { get; init; }
    public decimal RadiusKm { get; init; }
    public decimal? EscrowAmount { get; init; }
    public string Status { get; init; } = string.Empty;
    public DateTime? PublishedAt { get; init; }
    public List<LookupItem> Skills { get; init; } = new();
}
