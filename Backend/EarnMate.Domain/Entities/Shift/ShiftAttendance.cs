namespace EarnMate.Domain.Entities.Shift;

public class ShiftAttendance
{
    public int Id { get; set; }
    public int EmployerUserId { get; set; }
    public int StudentUserId { get; set; }
    public int ShiftId { get; set; }
    public int ApplicationId { get; set; }
    public DateTime? CheckedInAt { get; set; }
    public DateTime? CheckedOutAt { get; set; }
    public int? CheckedInByUserId { get; set; }
    public int? CheckedOutByUserId { get; set; }
    public DateTime CreatedAt { get; set; }
}
