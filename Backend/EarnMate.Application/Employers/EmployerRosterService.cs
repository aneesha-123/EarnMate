using EarnMate.Application.Auth;
using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Employers;

public class EmployerRosterService : IEmployerRosterService
{
    private static readonly TimeSpan EarlyCheckInWindow = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan LateCheckInGrace = TimeSpan.FromMinutes(60);

    private readonly IEmployerRosterRepository _roster;

    public EmployerRosterService(IEmployerRosterRepository roster)
    {
        _roster = roster;
    }

    public async Task<EmployerRosterResult> GetWeeklyRosterAsync(
        int employerUserId,
        DateTime? weekStart,
        CancellationToken cancellationToken = default
    )
    {
        var start = StartOfWeek(weekStart ?? DateTime.UtcNow);
        var end = start.AddDays(7);
        var rows = await _roster.ListHiredForWeekAsync(employerUserId, start, end, cancellationToken);

        var shifts = rows
            .GroupBy(row => row.ShiftId)
            .OrderBy(group => group.First().StartsAt)
            .Select(group =>
            {
                var first = group.First();
                return new EmployerRosterShift
                {
                    ShiftId = first.ShiftId,
                    Title = string.IsNullOrWhiteSpace(first.ShiftTitle) ? "Shift" : first.ShiftTitle,
                    StartsAt = first.StartsAt,
                    EndsAt = first.EndsAt,
                    StudentsNeeded = first.StudentsNeeded,
                    Students = group
                        .OrderBy(row => row.FullName)
                        .Select(row => new EmployerRosterStudent
                        {
                            ApplicationId = row.ApplicationId,
                            StudentUserId = row.StudentUserId,
                            FullName = row.FullName,
                            ProfileImageUrl = null,
                            ShiftTitle = string.IsNullOrWhiteSpace(row.ShiftTitle)
                                ? "Shift"
                                : row.ShiftTitle,
                            ShiftDate = row.StartsAt,
                            CheckedInAt = row.CheckedInAt,
                            CheckedOutAt = row.CheckedOutAt,
                            AttendanceStatus = AttendanceLabel(row.CheckedInAt, row.CheckedOutAt),
                            HasQr = row.HasQr,
                        })
                        .ToList(),
                };
            })
            .ToList();

        return new EmployerRosterResult
        {
            WeekStart = start,
            WeekEnd = end,
            Shifts = shifts,
        };
    }

    public async Task<(CheckInScanStatus Status, CheckInScanResult? Result)> CheckInFromQrAsync(
        int employerUserId,
        string? token,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return (CheckInScanStatus.Invalid, null);
        }

        var context = await _roster.GetScanContextByTokenHashAsync(
            employerUserId,
            RefreshTokenFactory.Hash(token.Trim()),
            cancellationToken
        );
        if (context is null)
        {
            return (CheckInScanStatus.Invalid, null);
        }

        // Token row must stay bound to the hired student and shift.
        if (context.CodeStudentUserId != context.StudentUserId)
        {
            return (CheckInScanStatus.Invalid, null);
        }

        // Status 4 and HiredAt mean hire + wage lock succeeded.
        if (context.Status != 4 || context.HiredAt is null)
        {
            return (CheckInScanStatus.NotHired, null);
        }

        var now = DateTime.UtcNow;
        var windowStart = context.StartsAt.Add(-EarlyCheckInWindow);
        var windowEnd = context.EndsAt.Add(LateCheckInGrace);
        if (now < windowStart || now > windowEnd)
        {
            return (CheckInScanStatus.Expired, null);
        }

        if (context.CheckedOutAt is not null)
        {
            return (CheckInScanStatus.AlreadyCompleted, null);
        }

        if (context.CheckedInAt is not null)
        {
            return (CheckInScanStatus.Duplicate, null);
        }

        var saved = await _roster.RecordCheckInAsync(
            employerUserId,
            context.StudentUserId,
            context.ShiftId,
            context.ApplicationId,
            now,
            cancellationToken
        );
        if (!saved)
        {
            return (CheckInScanStatus.Duplicate, null);
        }

        return (
            CheckInScanStatus.Succeeded,
            new CheckInScanResult
            {
                ApplicationId = context.ApplicationId,
                StudentName = context.FullName,
                ShiftTitle = string.IsNullOrWhiteSpace(context.RoleName) ? "Shift" : context.RoleName,
                CheckedInAt = now,
                AttendanceStatus = "Checked In",
            }
        );
    }

    private static string AttendanceLabel(DateTime? checkedInAt, DateTime? checkedOutAt)
    {
        if (checkedOutAt is not null)
        {
            return "Checked Out";
        }

        if (checkedInAt is not null)
        {
            return "Checked In";
        }

        return "Not Arrived";
    }

    // Monday 00:00 UTC for the week that contains the given instant.
    private static DateTime StartOfWeek(DateTime value)
    {
        var day = value.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(value.Date, DateTimeKind.Utc)
            : value.ToUniversalTime().Date;
        var offset = ((int)day.DayOfWeek + 6) % 7;
        return day.AddDays(-offset);
    }
}
