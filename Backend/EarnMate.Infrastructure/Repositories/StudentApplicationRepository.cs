using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Repositories;

public class StudentApplicationRepository : IStudentApplicationRepository
{
    private readonly EarnMateDbContext _db;

    public StudentApplicationRepository(EarnMateDbContext db)
    {
        _db = db;
    }

    public async Task<StudentApplyResult> ApplyAsync(
        int studentUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await _db.Set<StudentApplyRow>()
            .FromSqlInterpolated(
                $"""
                EXEC dbo.StudentApply
                    @StudentUserId = {studentUserId},
                    @ShiftId = {shiftId}
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var row = rows.FirstOrDefault();
        return new StudentApplyResult
        {
            Updated = row?.Updated ?? 0,
            ApplicationId = row?.ApplicationId,
        };
    }

    public async Task<StudentApplicationListResult> ListForStudentAsync(
        int studentUserId,
        StudentApplicationListQuery query,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await _db.Set<StudentApplicationListRow>()
            .FromSqlInterpolated(
                $"""
                EXEC dbo.StudentApplicationList
                    @StudentUserId = {studentUserId},
                    @Status = {query.Status},
                    @Keyword = {query.Keyword},
                    @Page = {query.Page},
                    @PageSize = {query.PageSize}
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return new StudentApplicationListResult
        {
            TotalCount = rows.FirstOrDefault()?.TotalCount ?? 0,
            Items = rows.Select(row => new StudentApplicationListItem
                {
                    Id = row.Id,
                    ShiftId = row.ShiftId,
                    RoleName = row.RoleName,
                    BusinessName = row.BusinessName,
                    HubName = row.HubName,
                    CategoryName = row.CategoryName,
                    FloorStation = row.FloorStation,
                    StartsAt = row.StartsAt,
                    EndsAt = row.EndsAt,
                    HourlyRateAmount = row.HourlyRateAmount,
                    EscrowAmount = row.EscrowAmount,
                    RadiusKm = row.RadiusKm,
                    SkillNames = row.SkillNames ?? string.Empty,
                    StatusName = row.StatusName,
                    Note = row.Note,
                    AppliedAt = row.AppliedAt,
                    OfferedAt = row.OfferedAt,
                    AcceptedAt = row.AcceptedAt,
                    HiredAt = row.HiredAt,
                })
                .ToList(),
        };
    }

    public async Task<int> OfferAcceptAsync(
        int studentUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await _db.Set<OfferAcceptRow>()
            .FromSqlInterpolated(
                $"""
                EXEC dbo.OfferAccept
                    @StudentUserId = {studentUserId},
                    @ApplicationId = {applicationId}
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return rows.FirstOrDefault()?.Updated ?? 0;
    }

    public async Task<CandidateQrContextRow?> GetQrContextAsync(
        int studentUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await _db.Set<CandidateQrContextRow>()
            .FromSqlInterpolated(
                $"""
                SELECT
                    a.Id AS ApplicationId,
                    a.ShiftId,
                    a.StudentUserId,
                    a.Status,
                    a.HiredAt,
                    sp.FullName,
                    COALESCE(role.Name, s.CustomRoleName) AS RoleName
                FROM dbo.ShiftApplication AS a
                INNER JOIN dbo.Shift AS s
                    ON s.Id = a.ShiftId
                INNER JOIN dbo.StudentProfile AS sp
                    ON sp.UserId = a.StudentUserId
                LEFT JOIN dbo.ShiftRoles AS role
                    ON role.Id = s.ShiftRoleId
                WHERE a.Id = {applicationId}
                  AND a.StudentUserId = {studentUserId}
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return rows.FirstOrDefault();
    }

    public async Task<string?> GetCheckInProtectedTokenAsync(
        int studentUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        return await _db.ShiftCheckInCodes
            .AsNoTracking()
            .Where(code => code.StudentUserId == studentUserId && code.ApplicationId == applicationId)
            .Select(code => code.ProtectedToken)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ApplicationNotifyContextRow?> GetNotifyContextForStudentAsync(
        int studentUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await _db.Set<ApplicationNotifyContextRow>()
            .FromSqlInterpolated(
                $"""
                SELECT
                    a.Id AS ApplicationId,
                    a.ShiftId,
                    a.StudentUserId,
                    s.EmployerUserId,
                    COALESCE(role.Name, s.CustomRoleName) AS RoleName
                FROM dbo.ShiftApplication AS a
                INNER JOIN dbo.Shift AS s
                    ON s.Id = a.ShiftId
                LEFT JOIN dbo.ShiftRoles AS role
                    ON role.Id = s.ShiftRoleId
                WHERE a.Id = {applicationId}
                  AND a.StudentUserId = {studentUserId}
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return rows.FirstOrDefault();
    }
}
