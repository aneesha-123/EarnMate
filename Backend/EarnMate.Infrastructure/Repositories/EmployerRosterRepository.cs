using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Shift;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Repositories;

public class EmployerRosterRepository : IEmployerRosterRepository
{
    private readonly EarnMateDbContext _db;

    public EmployerRosterRepository(EarnMateDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<EmployerRosterRow>> ListHiredForWeekAsync(
        int employerUserId,
        DateTime weekStartUtc,
        DateTime weekEndUtc,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await _db.Set<EmployerRosterRow>()
            .FromSqlInterpolated(
                $"""
                SELECT
                    s.Id AS ShiftId,
                    COALESCE(role.Name, s.CustomRoleName, N'Shift') AS ShiftTitle,
                    s.StartsAt,
                    s.EndsAt,
                    s.StudentsNeeded,
                    a.Id AS ApplicationId,
                    a.StudentUserId,
                    sp.FullName,
                    att.CheckedInAt,
                    att.CheckedOutAt,
                    CAST(CASE WHEN code.Id IS NULL THEN 0 ELSE 1 END AS bit) AS HasQr
                FROM dbo.ShiftApplication AS a
                INNER JOIN dbo.Shift AS s
                    ON s.Id = a.ShiftId
                   AND s.EmployerUserId = {employerUserId}
                INNER JOIN dbo.StudentProfile AS sp
                    ON sp.UserId = a.StudentUserId
                LEFT JOIN dbo.ShiftRoles AS role
                    ON role.Id = s.ShiftRoleId
                LEFT JOIN dbo.ShiftAttendance AS att
                    ON att.ApplicationId = a.Id
                LEFT JOIN dbo.ShiftCheckInCode AS code
                    ON code.ApplicationId = a.Id
                WHERE a.Status = 4
                  AND a.HiredAt IS NOT NULL
                  AND s.StartsAt >= {weekStartUtc}
                  AND s.StartsAt < {weekEndUtc}
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return rows;
    }

    public async Task<CheckInScanContextRow?> GetScanContextByTokenHashAsync(
        int employerUserId,
        string tokenHash,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await _db.Set<CheckInScanContextRow>()
            .FromSqlInterpolated(
                $"""
                SELECT
                    a.Id AS ApplicationId,
                    a.ShiftId,
                    a.StudentUserId,
                    code.StudentUserId AS CodeStudentUserId,
                    a.Status,
                    a.HiredAt,
                    s.StartsAt,
                    s.EndsAt,
                    sp.FullName,
                    COALESCE(role.Name, s.CustomRoleName) AS RoleName,
                    att.CheckedInAt,
                    att.CheckedOutAt
                FROM dbo.ShiftCheckInCode AS code
                INNER JOIN dbo.ShiftApplication AS a
                    ON a.Id = code.ApplicationId
                   AND a.StudentUserId = code.StudentUserId
                   AND a.ShiftId = code.ShiftId
                INNER JOIN dbo.Shift AS s
                    ON s.Id = code.ShiftId
                   AND s.EmployerUserId = code.EmployerUserId
                INNER JOIN dbo.StudentProfile AS sp
                    ON sp.UserId = code.StudentUserId
                LEFT JOIN dbo.ShiftRoles AS role
                    ON role.Id = s.ShiftRoleId
                LEFT JOIN dbo.ShiftAttendance AS att
                    ON att.ApplicationId = a.Id
                WHERE code.EmployerUserId = {employerUserId}
                  AND code.TokenHash = {tokenHash}
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return rows.FirstOrDefault();
    }

    public async Task<CheckoutCorrectionContextRow?> GetCorrectionContextAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await _db.Set<CheckoutCorrectionContextRow>()
            .FromSqlInterpolated(
                $"""
                SELECT
                    a.Id AS ApplicationId,
                    a.ShiftId,
                    a.StudentUserId,
                    s.StartsAt,
                    s.EndsAt,
                    sp.FullName,
                    COALESCE(role.Name, s.CustomRoleName) AS RoleName,
                    att.CheckedInAt,
                    att.CheckedOutAt
                FROM dbo.ShiftApplication AS a
                INNER JOIN dbo.Shift AS s
                    ON s.Id = a.ShiftId
                   AND s.EmployerUserId = {employerUserId}
                INNER JOIN dbo.StudentProfile AS sp
                    ON sp.UserId = a.StudentUserId
                LEFT JOIN dbo.ShiftRoles AS role
                    ON role.Id = s.ShiftRoleId
                LEFT JOIN dbo.ShiftAttendance AS att
                    ON att.ApplicationId = a.Id
                WHERE a.Id = {applicationId}
                  AND a.Status = 4
                  AND a.HiredAt IS NOT NULL
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return rows.FirstOrDefault();
    }

    public async Task<bool> RecordCheckInAsync(
        int employerUserId,
        int studentUserId,
        int shiftId,
        int applicationId,
        DateTime checkedInAtUtc,
        CancellationToken cancellationToken = default
    )
    {
        var existing = await _db.ShiftAttendances
            .FirstOrDefaultAsync(row => row.ApplicationId == applicationId, cancellationToken);

        if (existing is not null)
        {
            if (existing.CheckedInAt is not null)
            {
                return false;
            }

            existing.CheckedInAt = checkedInAtUtc;
            existing.CheckedInByUserId = employerUserId;
            await _db.SaveChangesAsync(cancellationToken);
            return true;
        }

        _db.ShiftAttendances.Add(
            new ShiftAttendance
            {
                EmployerUserId = employerUserId,
                StudentUserId = studentUserId,
                ShiftId = shiftId,
                ApplicationId = applicationId,
                CheckedInAt = checkedInAtUtc,
                CheckedInByUserId = employerUserId,
                CreatedAt = checkedInAtUtc,
            }
        );

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            return false;
        }
    }

    public async Task<bool> RecordCheckOutAsync(
        int employerUserId,
        int applicationId,
        DateTime checkedOutAt,
        CancellationToken cancellationToken = default
    )
    {
        var existing = await _db.ShiftAttendances.FirstOrDefaultAsync(
            row => row.ApplicationId == applicationId && row.EmployerUserId == employerUserId,
            cancellationToken
        );

        if (existing is null || existing.CheckedInAt is null || existing.CheckedOutAt is not null)
        {
            return false;
        }

        if (checkedOutAt < existing.CheckedInAt.Value)
        {
            return false;
        }

        existing.CheckedOutAt = checkedOutAt;
        existing.CheckedOutByUserId = employerUserId;
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
