namespace EarnMate.Application.Models.DTO;

public class ApplicationNotifyContextRow
{
    public int ApplicationId { get; set; }

    public int ShiftId { get; set; }

    public int StudentUserId { get; set; }

    public int EmployerUserId { get; set; }

    public string? RoleName { get; set; }
}
