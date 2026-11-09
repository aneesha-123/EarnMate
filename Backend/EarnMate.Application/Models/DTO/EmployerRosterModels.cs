namespace EarnMate.Application.Models.DTO;

public class EmployerRosterQuery
{
    public DateTime? WeekStart { get; init; }
}

public class EmployerRosterResult
{
    public DateTime WeekStart { get; init; }
    public DateTime WeekEnd { get; init; }
    public IReadOnlyList<EmployerRosterShift> Shifts { get; init; } = Array.Empty<EmployerRosterShift>();
}

public class EmployerRosterShift
{
    public int ShiftId { get; init; }
    public string Title { get; init; } = string.Empty;
    public DateTime StartsAt { get; init; }
    public DateTime EndsAt { get; init; }
    public int StudentsNeeded { get; init; }
    public IReadOnlyList<EmployerRosterStudent> Students { get; init; } =
        Array.Empty<EmployerRosterStudent>();
}

public class EmployerRosterStudent
{
    public int ApplicationId { get; init; }
    public int StudentUserId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string? ProfileImageUrl { get; init; }
    public string ShiftTitle { get; init; } = string.Empty;
    public DateTime ShiftDate { get; init; }
    public DateTime? CheckedInAt { get; init; }
    public DateTime? CheckedOutAt { get; init; }
    public string AttendanceStatus { get; init; } = "Not Arrived";
    public bool HasQr { get; init; }
}

public class EmployerRosterRow
{
    public int ShiftId { get; set; }
    public string ShiftTitle { get; set; } = string.Empty;
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public int StudentsNeeded { get; set; }
    public int ApplicationId { get; set; }
    public int StudentUserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public DateTime? CheckedInAt { get; set; }
    public DateTime? CheckedOutAt { get; set; }
    public bool HasQr { get; set; }
}

public class CheckInScanRequest
{
    public string Token { get; set; } = string.Empty;
}

public class CheckInScanContextRow
{
    public int ApplicationId { get; set; }
    public int ShiftId { get; set; }
    public int StudentUserId { get; set; }
    public int CodeStudentUserId { get; set; }
    public byte Status { get; set; }
    public DateTime? HiredAt { get; set; }
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? RoleName { get; set; }
    public DateTime? CheckedInAt { get; set; }
    public DateTime? CheckedOutAt { get; set; }
}

public class CheckInScanResult
{
    public int ApplicationId { get; init; }
    public string StudentName { get; init; } = string.Empty;
    public string ShiftTitle { get; init; } = string.Empty;
    public DateTime CheckedInAt { get; init; }
    public string AttendanceStatus { get; init; } = "Checked In";
}

public enum CheckInScanStatus
{
    Invalid = 0,
    Succeeded = 1,
    Expired = 2,
    Duplicate = 3,
    NotHired = 4,
    AlreadyCompleted = 5,
}
