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
}
