namespace EarnMate.Domain.Entities.Shift;

public class Shift
{
    public int Id { get; set; }
    public int EmployerUserId { get; set; }
    public int? ShiftRoleId { get; set; }
    public string? CustomRoleName { get; set; }
    public int StudentsNeeded { get; set; }
    public string FloorStation { get; set; } = string.Empty;
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public bool IsUrgent { get; set; }
    public int HourlyRateId { get; set; }
    public decimal RadiusKm { get; set; }
    public ShiftStatus Status { get; set; }
    public decimal? EscrowAmount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? PublishedAt { get; set; }
    public List<ShiftSkill> Skills { get; set; } = new();
}
