using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Shift;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Repositories;

public class CandidateListRepository : ICandidateListRepository
{
    private readonly EarnMateDbContext _db;

    public CandidateListRepository(EarnMateDbContext db)
    {
        _db = db;
    }

    public async Task<CandidateListResult> ListForEmployerAsync(
        int employerUserId,
        CandidateListQuery query,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await _db.Set<CandidateListRow>()
            .FromSqlInterpolated(
                $"""
                EXEC dbo.CandidateList
                    @EmployerUserId = {employerUserId},
                    @Status = {query.Status},
                    @Keyword = {query.Keyword},
                    @CollegeId = {query.CollegeId},
                    @Page = {query.Page},
                    @PageSize = {query.PageSize}
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return new CandidateListResult
        {
            TotalCount = rows.FirstOrDefault()?.TotalCount ?? 0,
            Items = rows.Select(row => new CandidateListItem
                {
                    Id = row.Id,
                    StudentUserId = row.StudentUserId,
                    FullName = row.FullName,
                    CollegeId = row.CollegeId,
                    CollegeName = row.CollegeName,
                    CourseName = row.CourseName,
                    SemesterName = row.SemesterName,
                    RoleName = row.RoleName,
                    StartsAt = row.StartsAt,
                    EndsAt = row.EndsAt,
                    HourlyRateAmount = row.HourlyRateAmount,
                    Note = row.Note,
                    SkillNames = row.SkillNames ?? string.Empty,
                    StatusName = row.StatusName,
                    AppliedAt = row.AppliedAt,
                    ShiftId = row.ShiftId,
                })
                .ToList(),
        };
    }

    public async Task<CandidateDetail?> GetForEmployerAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await _db.Set<CandidateDetailRow>()
            .FromSqlInterpolated(
                $"""
                EXEC dbo.CandidateDetail
                    @EmployerUserId = {employerUserId},
                    @ApplicationId = {applicationId}
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var row = rows.FirstOrDefault();
        if (row is null)
        {
            return null;
        }

        return new CandidateDetail
        {
            Id = row.Id,
            StudentUserId = row.StudentUserId,
            FullName = row.FullName,
            CollegeId = row.CollegeId,
            CollegeName = row.CollegeName,
            CourseName = row.CourseName,
            SemesterName = row.SemesterName,
            RoleName = row.RoleName,
            FloorStation = row.FloorStation,
            StartsAt = row.StartsAt,
            EndsAt = row.EndsAt,
            HourlyRateAmount = row.HourlyRateAmount,
            EscrowAmount = row.EscrowAmount,
            RadiusKm = row.RadiusKm,
            Note = row.Note,
            SkillNames = row.SkillNames ?? string.Empty,
            StatusName = row.StatusName,
            AcceptedAt = row.AcceptedAt,
            AppliedAt = row.AppliedAt,
            ShiftId = row.ShiftId,
            BusinessName = row.BusinessName,
            HubName = row.HubName,
        };
    }

    public async Task<bool> ShortlistAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await _db.Set<CandidateUpdateRow>()
            .FromSqlInterpolated(
                $"""
                EXEC dbo.CandidateShortlist
                    @EmployerUserId = {employerUserId},
                    @ApplicationId = {applicationId}
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return rows.FirstOrDefault()?.Updated == 1;
    }

    public async Task<int> OfferAsync(
        int employerUserId,
        int applicationId,
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await _db.Set<CandidateUpdateRow>()
            .FromSqlInterpolated(
                $"""
                EXEC dbo.CandidateOffer
                    @EmployerUserId = {employerUserId},
                    @ApplicationId = {applicationId},
                    @ShiftId = {shiftId}
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return rows.FirstOrDefault()?.Updated ?? 0;
    }

    public async Task<CandidateHireResult> HireAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await _db.Set<CandidateHireRow>()
            .FromSqlInterpolated(
                $"""
                EXEC dbo.CandidateHire
                    @EmployerUserId = {employerUserId},
                    @ApplicationId = {applicationId}
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var row = rows.FirstOrDefault();
        return new CandidateHireResult
        {
            Updated = row?.Updated ?? 0,
            EscrowAmount = row?.EscrowAmount,
        };
    }

    public async Task<int> DeclineAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await _db.Set<CandidateUpdateRow>()
            .FromSqlInterpolated(
                $"""
                EXEC dbo.CandidateDecline
                    @EmployerUserId = {employerUserId},
                    @ApplicationId = {applicationId}
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return rows.FirstOrDefault()?.Updated ?? 0;
    }

    public async Task<CandidateInviteResult> InviteAsync(
        int employerUserId,
        int studentUserId,
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await _db.Set<CandidateInviteRow>()
            .FromSqlInterpolated(
                $"""
                EXEC dbo.CandidateInvite
                    @EmployerUserId = {employerUserId},
                    @StudentUserId = {studentUserId},
                    @ShiftId = {shiftId}
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var row = rows.FirstOrDefault();
        return new CandidateInviteResult
        {
            Updated = row?.Updated ?? 0,
            ApplicationId = row?.ApplicationId,
        };
    }

    public async Task<CandidateQrContextRow?> GetQrContextAsync(
        int employerUserId,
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
                   AND s.EmployerUserId = {employerUserId}
                INNER JOIN dbo.StudentProfile AS sp
                    ON sp.UserId = a.StudentUserId
                LEFT JOIN dbo.ShiftRoles AS role
                    ON role.Id = s.ShiftRoleId
                WHERE a.Id = {applicationId}
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return rows.FirstOrDefault();
    }

    public async Task<string?> GetCheckInProtectedTokenAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        return await _db.ShiftCheckInCodes
            .AsNoTracking()
            .Where(code => code.EmployerUserId == employerUserId && code.ApplicationId == applicationId)
            .Select(code => code.ProtectedToken)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> SaveCheckInCodeAsync(
        int employerUserId,
        int studentUserId,
        int shiftId,
        int applicationId,
        string tokenHash,
        string protectedToken,
        CancellationToken cancellationToken = default
    )
    {
        var existing = await _db.ShiftCheckInCodes
            .AsNoTracking()
            .AnyAsync(
                code => code.EmployerUserId == employerUserId && code.ApplicationId == applicationId,
                cancellationToken
            );
        if (existing)
        {
            return false;
        }

        // TokenHash is SHA-256. ProtectedToken is the Data Protection ciphertext.
        // The raw token is not stored; it is returned once and can be decrypted later for View QR.
        _db.ShiftCheckInCodes.Add(new ShiftCheckInCode
        {
            EmployerUserId = employerUserId,
            StudentUserId = studentUserId,
            ShiftId = shiftId,
            ApplicationId = applicationId,
            TokenHash = tokenHash,
            ProtectedToken = protectedToken,
            CreatedAt = DateTime.UtcNow,
        });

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

    public async Task<bool> ReplaceCheckInCodeAsync(
        int employerUserId,
        int studentUserId,
        int shiftId,
        int applicationId,
        string tokenHash,
        string protectedToken,
        CancellationToken cancellationToken = default
    )
    {
        var existing = await _db.ShiftCheckInCodes.FirstOrDefaultAsync(
            code => code.EmployerUserId == employerUserId && code.ApplicationId == applicationId,
            cancellationToken
        );

        if (existing is null)
        {
            return await SaveCheckInCodeAsync(
                employerUserId,
                studentUserId,
                shiftId,
                applicationId,
                tokenHash,
                protectedToken,
                cancellationToken
            );
        }

        existing.TokenHash = tokenHash;
        existing.ProtectedToken = protectedToken;
        existing.StudentUserId = studentUserId;
        existing.ShiftId = shiftId;
        existing.CreatedAt = DateTime.UtcNow;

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
}
