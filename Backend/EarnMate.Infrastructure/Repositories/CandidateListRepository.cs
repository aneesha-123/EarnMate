using System.Data;
using System.Data.Common;
using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Shift;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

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

    public async Task<HireLockContext?> GetHireLockContextAsync(
        int employerUserId,
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        await _db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var connection = _db.Database.GetDbConnection();
            await using var command = CreateCommand(
                connection,
                """
                SELECT
                    a.Id,
                    a.ShiftId,
                    a.StudentUserId,
                    a.Status,
                    a.AcceptedAt,
                    s.StudentsNeeded,
                    s.Status,
                    s.StartsAt,
                    s.EndsAt,
                    rate.Amount
                FROM dbo.ShiftApplication AS a WITH (UPDLOCK, HOLDLOCK, ROWLOCK)
                INNER JOIN dbo.Shift AS s WITH (UPDLOCK, HOLDLOCK, ROWLOCK)
                    ON s.Id = a.ShiftId
                   AND s.EmployerUserId = @employerUserId
                INNER JOIN dbo.HourlyRates AS rate
                    ON rate.Id = s.HourlyRateId
                WHERE a.Id = @applicationId;
                """
            );
            AddParameter(command, "@employerUserId", employerUserId);
            AddParameter(command, "@applicationId", applicationId);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            return new HireLockContext
            {
                ApplicationId = reader.GetInt32(0),
                ShiftId = reader.GetInt32(1),
                StudentUserId = reader.GetInt32(2),
                ApplicationStatus = reader.GetByte(3),
                AcceptedAt = reader.IsDBNull(4)
                    ? null
                    : DateTime.SpecifyKind(reader.GetDateTime(4), DateTimeKind.Utc),
                StudentsNeeded = reader.GetInt32(5),
                ShiftStatus = reader.GetInt32(6),
                StartsAt = DateTime.SpecifyKind(reader.GetDateTime(7), DateTimeKind.Utc),
                EndsAt = DateTime.SpecifyKind(reader.GetDateTime(8), DateTimeKind.Utc),
                HourlyRateAmount = reader.GetInt32(9),
            };
        }
        finally
        {
            await _db.Database.CloseConnectionAsync();
        }
    }

    public async Task<int> CountHiredApplicationsForShiftAsync(
        int shiftId,
        CancellationToken cancellationToken = default
    )
    {
        await _db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var connection = _db.Database.GetDbConnection();
            await using var command = CreateCommand(
                connection,
                """
                SELECT COUNT(*)
                FROM dbo.ShiftApplication WITH (UPDLOCK, HOLDLOCK, ROWLOCK)
                WHERE ShiftId = @shiftId
                  AND Status = 4;
                """
            );
            AddParameter(command, "@shiftId", shiftId);
            var scalar = await command.ExecuteScalarAsync(cancellationToken);
            return Convert.ToInt32(scalar);
        }
        finally
        {
            await _db.Database.CloseConnectionAsync();
        }
    }

    public async Task<bool> IsStudentHiredOnShiftAsync(
        int shiftId,
        int studentUserId,
        CancellationToken cancellationToken = default
    )
    {
        await _db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var connection = _db.Database.GetDbConnection();
            await using var command = CreateCommand(
                connection,
                """
                SELECT CASE WHEN EXISTS (
                    SELECT 1
                    FROM dbo.ShiftApplication WITH (UPDLOCK, HOLDLOCK, ROWLOCK)
                    WHERE ShiftId = @shiftId
                      AND StudentUserId = @studentUserId
                      AND Status = 4
                ) THEN 1 ELSE 0 END;
                """
            );
            AddParameter(command, "@shiftId", shiftId);
            AddParameter(command, "@studentUserId", studentUserId);
            var scalar = await command.ExecuteScalarAsync(cancellationToken);
            return Convert.ToInt32(scalar) == 1;
        }
        finally
        {
            await _db.Database.CloseConnectionAsync();
        }
    }

    public async Task<bool> TryMarkApplicationHiredAsync(
        int applicationId,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await _db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE dbo.ShiftApplication
            SET Status = 4,
                HiredAt = SYSUTCDATETIME()
            WHERE Id = {applicationId}
              AND Status = 6
              AND AcceptedAt IS NOT NULL;
            """,
            cancellationToken
        );
        return rows == 1;
    }

    private DbCommand CreateCommand(DbConnection connection, string sql)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandType = CommandType.Text;
        var currentTransaction = _db.Database.CurrentTransaction;
        if (currentTransaction is not null)
        {
            command.Transaction = currentTransaction.GetDbTransaction();
        }

        return command;
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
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
