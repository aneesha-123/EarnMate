namespace EarnMate.Domain.Entities.Shift;

public class ShiftCheckInCode
{
    public int Id { get; set; }
    public int EmployerUserId { get; set; }
    public int StudentUserId { get; set; }
    public int ShiftId { get; set; }
    public int ApplicationId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public string ProtectedToken { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
