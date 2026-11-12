using EarnMate.Application.Auth;
using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Notifications;
using Microsoft.Extensions.Logging;

namespace EarnMate.Application.Employers;

public class EmployerRosterService : IEmployerRosterService
{
    private static readonly TimeSpan EarlyCheckInWindow = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan LateCheckInGrace = TimeSpan.FromMinutes(60);

    private readonly IEmployerRosterRepository _roster;
    private readonly INotificationDeliveryService _notifications;
    private readonly ILogger<EmployerRosterService> _logger;

    public EmployerRosterService(
        IEmployerRosterRepository roster,
        INotificationDeliveryService notifications,
        ILogger<EmployerRosterService> logger
    )
    {
        _roster = roster;
        _notifications = notifications;
        _logger = logger;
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
        var now = ShopLocalNow();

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
                        .Select(row =>
                        {
                            var workedMinutes = WorkedMinutes(row.CheckedInAt, row.CheckedOutAt);
                            return new EmployerRosterStudent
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
                                WorkedMinutes = workedMinutes,
                                WorkedHoursLabel = FormatWorkedHours(workedMinutes),
                                AttendanceStatus = AttendanceLabel(row.CheckedInAt, row.CheckedOutAt),
                                NeedsCheckoutCorrection = NeedsCheckoutCorrection(
                                    row.CheckedInAt,
                                    row.CheckedOutAt,
                                    row.EndsAt,
                                    now
                                ),
                                HasQr = row.HasQr,
                            };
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

        // Shift StartsAt/EndsAt are shop wall-clock times (IST), not UTC.
        var now = ShopLocalNow();
        var windowStart = context.StartsAt.Add(-EarlyCheckInWindow);
        var windowEnd = context.EndsAt.Add(LateCheckInGrace);
        var shiftTitle = string.IsNullOrWhiteSpace(context.RoleName) ? "Shift" : context.RoleName;

        if (context.CheckedOutAt is not null)
        {
            return (CheckInScanStatus.AlreadyCompleted, null);
        }

        // Second scan while checked in → check-out.
        if (context.CheckedInAt is not null)
        {
            if (now > windowEnd)
            {
                return (CheckInScanStatus.CheckoutWindowClosed, null);
            }

            var savedOut = await _roster.RecordCheckOutAsync(
                employerUserId,
                context.ApplicationId,
                now,
                cancellationToken
            );
            if (!savedOut)
            {
                return (CheckInScanStatus.AlreadyCompleted, null);
            }

            var workedMinutes = WorkedMinutes(context.CheckedInAt, now) ?? 0;
            return (
                CheckInScanStatus.Succeeded,
                new CheckInScanResult
                {
                    ApplicationId = context.ApplicationId,
                    StudentName = context.FullName,
                    ShiftTitle = shiftTitle,
                    Action = "CheckOut",
                    CheckedInAt = context.CheckedInAt,
                    CheckedOutAt = now,
                    WorkedMinutes = workedMinutes,
                    WorkedHoursLabel = FormatWorkedHours(workedMinutes),
                    AttendanceStatus = "Checked Out",
                }
            );
        }

        if (now < windowStart || now > windowEnd)
        {
            return (CheckInScanStatus.Expired, null);
        }

        var savedIn = await _roster.RecordCheckInAsync(
            employerUserId,
            context.StudentUserId,
            context.ShiftId,
            context.ApplicationId,
            now,
            cancellationToken
        );
        if (!savedIn)
        {
            return (CheckInScanStatus.Duplicate, null);
        }

        // Employer scanned (actor) — notify the student only.
        if (context.StudentUserId > 0 && context.StudentUserId != employerUserId)
        {
            await _notifications.TryDeliverAsync(
                context.StudentUserId,
                new CreateNotificationRequest
                {
                    Title = "Check-in confirmed",
                    Message = $"Your check-in for {shiftTitle} was recorded.",
                    Type = NotificationTypes.AttendanceCheckIn,
                    ReferenceId = context.ApplicationId,
                    ReferenceType = NotificationReferenceTypes.ShiftApplication,
                },
                _logger,
                cancellationToken
            );
        }

        return (
            CheckInScanStatus.Succeeded,
            new CheckInScanResult
            {
                ApplicationId = context.ApplicationId,
                StudentName = context.FullName,
                ShiftTitle = shiftTitle,
                Action = "CheckIn",
                CheckedInAt = now,
                CheckedOutAt = null,
                WorkedMinutes = null,
                WorkedHoursLabel = null,
                AttendanceStatus = "Checked In",
            }
        );
    }

    public async Task<(CheckoutCorrectionStatus Status, CheckoutCorrectionResult? Result)> CorrectCheckoutAsync(
        int employerUserId,
        int applicationId,
        DateTime? checkedOutAt,
        CancellationToken cancellationToken = default
    )
    {
        var context = await _roster.GetCorrectionContextAsync(
            employerUserId,
            applicationId,
            cancellationToken
        );
        if (context is null)
        {
            return (CheckoutCorrectionStatus.NotFound, null);
        }

        if (context.CheckedInAt is null)
        {
            return (CheckoutCorrectionStatus.NotCheckedIn, null);
        }

        if (context.CheckedOutAt is not null)
        {
            return (CheckoutCorrectionStatus.AlreadyCompleted, null);
        }

        var now = ShopLocalNow();
        var approvedOut = checkedOutAt ?? PreferApprovedCheckoutTime(context.CheckedInAt.Value, context.EndsAt, now);

        if (approvedOut < context.CheckedInAt.Value)
        {
            return (CheckoutCorrectionStatus.InvalidTime, null);
        }

        var saved = await _roster.RecordCheckOutAsync(
            employerUserId,
            applicationId,
            approvedOut,
            cancellationToken
        );
        if (!saved)
        {
            return (CheckoutCorrectionStatus.AlreadyCompleted, null);
        }

        var workedMinutes = WorkedMinutes(context.CheckedInAt, approvedOut) ?? 0;
        var shiftTitle = string.IsNullOrWhiteSpace(context.RoleName) ? "Shift" : context.RoleName;
        return (
            CheckoutCorrectionStatus.Succeeded,
            new CheckoutCorrectionResult
            {
                ApplicationId = context.ApplicationId,
                StudentName = context.FullName,
                ShiftTitle = shiftTitle,
                CheckedInAt = context.CheckedInAt.Value,
                CheckedOutAt = approvedOut,
                WorkedMinutes = workedMinutes,
                WorkedHoursLabel = FormatWorkedHours(workedMinutes) ?? string.Empty,
                AttendanceStatus = "Checked Out",
            }
        );
    }

    private static DateTime PreferApprovedCheckoutTime(DateTime checkedInAt, DateTime endsAt, DateTime now)
    {
        // Prefer scheduled end when the shift is over; otherwise use current shop time.
        var candidate = now >= endsAt ? endsAt : now;
        return candidate < checkedInAt ? checkedInAt : candidate;
    }

    private static bool NeedsCheckoutCorrection(
        DateTime? checkedInAt,
        DateTime? checkedOutAt,
        DateTime endsAt,
        DateTime now
    )
    {
        if (checkedInAt is null || checkedOutAt is not null)
        {
            return false;
        }

        return now > endsAt.Add(LateCheckInGrace);
    }

    private static int? WorkedMinutes(DateTime? checkedInAt, DateTime? checkedOutAt)
    {
        if (checkedInAt is null || checkedOutAt is null)
        {
            return null;
        }

        var minutes = (int)Math.Round((checkedOutAt.Value - checkedInAt.Value).TotalMinutes);
        return Math.Max(minutes, 0);
    }

    private static string? FormatWorkedHours(int? workedMinutes)
    {
        if (workedMinutes is null)
        {
            return null;
        }

        var minutes = workedMinutes.Value;
        var hours = minutes / 60;
        var remain = minutes % 60;
        if (hours == 0)
        {
            return $"{remain} min";
        }

        if (remain == 0)
        {
            return hours == 1 ? "1 hr" : $"{hours} hrs";
        }

        return $"{hours} hr {remain} min";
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

    private static DateTime ShopLocalNow()
    {
        var zoneId = OperatingSystem.IsWindows() ? "India Standard Time" : "Asia/Kolkata";
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone);
    }
}
