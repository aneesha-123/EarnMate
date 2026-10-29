namespace EarnMate.Application.Models.DTO;

public class SaveShiftRequest
{
    public int? ShiftRoleId { get; set; }
    public string? CustomRoleName { get; set; }
    public int StudentsNeeded { get; set; }
    public string FloorStation { get; set; } = string.Empty;
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public bool IsUrgent { get; set; }
    public int HourlyRateId { get; set; }
    public List<int> SkillIds { get; set; } = new();
    public decimal RadiusKm { get; set; }
}
