using EarnMate.Domain.Entities.Auth;
using EarnMate.Domain.Entities.Employer;
using EarnMate.Domain.Entities.Shift;
using EarnMate.Domain.Entities.Student;
using EarnMate.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Tests.Payments;

/// <summary>
/// Idempotent minimal graph for EarnMate_WebhookValidation SQL payment tests.
/// Does not touch the shared EarnMate database. Does not enable providers.
/// </summary>
public static class ValidationDbGraphSeed
{
    public const string EmployerEmail = "p9.validation.employer@earnmate.local";
    public const string StudentEmailA = "p9.validation.student.a@earnmate.local";
    public const string StudentEmailB = "p9.validation.student.b@earnmate.local";
    public const string SeedFloorStation = "P9-Validation-Seed";

    public sealed record SeedIds(
        int EmployerUserId,
        int StudentUserIdA,
        int StudentUserIdB,
        int HourlyRateId,
        int ShiftId
    );

    /// <summary>
    /// Ensures dbo.ShiftApplication exists (SQL-only table; not in EF migrations).
    /// Safe to run repeatedly against EarnMate_WebhookValidation only.
    /// </summary>
    public static async Task EnsureShiftApplicationTableAsync(
        EarnMateDbContext db,
        CancellationToken cancellationToken = default
    )
    {
        await db.Database.ExecuteSqlRawAsync(
            """
            IF OBJECT_ID(N'dbo.ShiftApplication', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.ShiftApplication
                (
                    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ShiftApplication PRIMARY KEY,
                    ShiftId INT NOT NULL,
                    StudentUserId INT NOT NULL,
                    Status TINYINT NOT NULL,
                    Note NVARCHAR(1000) NULL,
                    CreatedAt DATETIME2 NOT NULL,
                    OfferedAt DATETIME2 NULL,
                    HiredAt DATETIME2 NULL,
                    AcceptedAt DATETIME2 NULL,
                    CONSTRAINT FK_ShiftApplication_Shift
                        FOREIGN KEY (ShiftId) REFERENCES dbo.Shift(Id),
                    CONSTRAINT FK_ShiftApplication_Student
                        FOREIGN KEY (StudentUserId) REFERENCES dbo.Users(Id),
                    CONSTRAINT UQ_ShiftApplication_Shift_Student
                        UNIQUE (ShiftId, StudentUserId)
                );
                CREATE INDEX IX_ShiftApplication_ShiftId ON dbo.ShiftApplication(ShiftId);
                CREATE INDEX IX_ShiftApplication_StudentUserId ON dbo.ShiftApplication(StudentUserId);
            END
            """,
            cancellationToken
        );
    }

    public static async Task EnsureCandidateDetailProcedureAsync(
        EarnMateDbContext db,
        CancellationToken cancellationToken = default
    )
    {
        // Hire path calls dbo.CandidateDetail; EF migrations do not create SQL-only procs.
        // Check + create is not atomic across test fixtures — swallow duplicate-object races.
        await db.Database.ExecuteSqlRawAsync(
            """
            IF OBJECT_ID(N'dbo.CandidateDetail', N'P') IS NULL
            BEGIN
                BEGIN TRY
                    EXEC(N'
                    CREATE PROCEDURE dbo.CandidateDetail
                        @EmployerUserId int,
                        @ApplicationId int
                    AS
                    BEGIN
                        SET NOCOUNT ON;
                        SELECT
                            a.Id,
                            a.StudentUserId,
                            sp.FullName,
                            sp.CollegeId,
                            college.Name AS CollegeName,
                            course.Name AS CourseName,
                            semester.Name AS SemesterName,
                            COALESCE(role.Name, s.CustomRoleName) AS RoleName,
                            s.FloorStation,
                            s.StartsAt,
                            s.EndsAt,
                            rate.Amount AS HourlyRateAmount,
                            s.EscrowAmount,
                            s.RadiusKm,
                            a.Note,
                            skills.SkillNames,
                            CASE a.Status
                                WHEN 1 THEN N''review''
                                WHEN 2 THEN N''shortlisted''
                                WHEN 3 THEN N''interview''
                                WHEN 4 THEN N''hired''
                                WHEN 5 THEN N''declined''
                                WHEN 6 THEN CASE WHEN a.AcceptedAt IS NULL THEN N''offered'' ELSE N''accepted'' END
                            END AS StatusName,
                            a.AcceptedAt,
                            a.CreatedAt AS AppliedAt,
                            a.ShiftId,
                            employer.BusinessName,
                            hub.Name AS HubName
                        FROM dbo.ShiftApplication AS a
                        INNER JOIN dbo.Shift AS s
                            ON s.Id = a.ShiftId
                           AND s.EmployerUserId = @EmployerUserId
                           AND s.Status = 2
                        INNER JOIN dbo.StudentProfile AS sp
                            ON sp.UserId = a.StudentUserId
                        INNER JOIN dbo.Colleges AS college
                            ON college.Id = sp.CollegeId
                        INNER JOIN dbo.Courses AS course
                            ON course.Id = sp.CourseId
                        INNER JOIN dbo.Semesters AS semester
                            ON semester.Id = sp.SemesterId
                        LEFT JOIN dbo.ShiftRoles AS role
                            ON role.Id = s.ShiftRoleId
                        INNER JOIN dbo.HourlyRates AS rate
                            ON rate.Id = s.HourlyRateId
                        INNER JOIN dbo.EmployerProfile AS employer
                            ON employer.UserId = s.EmployerUserId
                        INNER JOIN dbo.Hubs AS hub
                            ON hub.Id = employer.HubId
                        OUTER APPLY
                        (
                            SELECT STRING_AGG(sk.Name, N'', '') WITHIN GROUP (ORDER BY sk.Id) AS SkillNames
                            FROM dbo.ShiftSkill AS link
                            INNER JOIN dbo.Skills AS sk
                                ON sk.Id = link.SkillId
                            WHERE link.ShiftId = s.Id
                        ) AS skills
                        WHERE a.Id = @ApplicationId;
                    END');
                END TRY
                BEGIN CATCH
                    -- 2714 = object already exists (parallel fixture init)
                    IF ERROR_NUMBER() <> 2714 THROW;
                END CATCH
            END
            """,
            cancellationToken
        );
    }

    public static async Task<SeedIds> EnsureAsync(
        EarnMateDbContext db,
        CancellationToken cancellationToken = default
    )
    {
        await EnsureShiftApplicationTableAsync(db, cancellationToken);
        await EnsureCandidateDetailProcedureAsync(db, cancellationToken);

        var hourlyRateId = await db.HourlyRates.AsNoTracking()
            .OrderBy(r => r.Id)
            .Select(r => r.Id)
            .FirstAsync(cancellationToken);

        var collegeId = await db.Colleges.AsNoTracking()
            .OrderBy(c => c.Id)
            .Select(c => c.Id)
            .FirstAsync(cancellationToken);
        var courseId = await db.Courses.AsNoTracking()
            .OrderBy(c => c.Id)
            .Select(c => c.Id)
            .FirstAsync(cancellationToken);
        var semesterId = await db.Semesters.AsNoTracking()
            .OrderBy(s => s.Id)
            .Select(s => s.Id)
            .FirstAsync(cancellationToken);
        var hubId = await db.Hubs.AsNoTracking()
            .OrderBy(h => h.Id)
            .Select(h => h.Id)
            .FirstAsync(cancellationToken);
        var categoryId = await db.BusinessCategories.AsNoTracking()
            .OrderBy(c => c.Id)
            .Select(c => c.Id)
            .FirstAsync(cancellationToken);

        var employerUserId = await EnsureUserAsync(
            db,
            EmployerEmail,
            roleId: 2,
            cancellationToken
        );
        await EnsureEmployerProfileAsync(db, employerUserId, hubId, categoryId, cancellationToken);

        var studentA = await EnsureUserAsync(db, StudentEmailA, roleId: 1, cancellationToken);
        var studentB = await EnsureUserAsync(db, StudentEmailB, roleId: 1, cancellationToken);
        await EnsureStudentProfileAsync(
            db,
            studentA,
            "P9 Student A",
            collegeId,
            courseId,
            semesterId,
            cancellationToken
        );
        await EnsureStudentProfileAsync(
            db,
            studentB,
            "P9 Student B",
            collegeId,
            courseId,
            semesterId,
            cancellationToken
        );

        var shiftId = await EnsureSeedShiftAsync(
            db,
            employerUserId,
            hourlyRateId,
            cancellationToken
        );

        return new SeedIds(employerUserId, studentA, studentB, hourlyRateId, shiftId);
    }

    private static async Task<int> EnsureUserAsync(
        EarnMateDbContext db,
        string email,
        int roleId,
        CancellationToken cancellationToken
    )
    {
        var existing = await db.Users.AsNoTracking()
            .Where(u => u.Email == email)
            .Select(u => u.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (existing != 0)
        {
            return existing;
        }

        var now = DateTime.UtcNow;
        var user = new User
        {
            RoleId = roleId,
            Email = email,
            // Placeholder hash — never used for login in validation tests.
            PasswordHash = "VALIDATION_ONLY_NOT_A_LOGIN",
            Locale = "en",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return user.Id;
        }
        catch (DbUpdateException)
        {
            db.Entry(user).State = EntityState.Detached;
            var raced = await db.Users.AsNoTracking()
                .Where(u => u.Email == email)
                .Select(u => u.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (raced == 0)
            {
                throw;
            }

            return raced;
        }
    }

    private static async Task EnsureEmployerProfileAsync(
        EarnMateDbContext db,
        int userId,
        int hubId,
        int categoryId,
        CancellationToken cancellationToken
    )
    {
        var exists = await db.EmployerProfiles.AsNoTracking()
            .AnyAsync(p => p.UserId == userId, cancellationToken);
        if (exists)
        {
            return;
        }

        var profile = new EmployerProfile
        {
            UserId = userId,
            BusinessName = "P9 Validation Employer",
            BusinessCategoryId = categoryId,
            HubId = hubId,
            PanNumber = "P9VAL0001",
            OwnerName = "P9 Owner",
            AcceptedTerms = true,
        };
        db.EmployerProfiles.Add(profile);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.Entry(profile).State = EntityState.Detached;
            if (
                !await db.EmployerProfiles.AsNoTracking()
                    .AnyAsync(p => p.UserId == userId, cancellationToken)
            )
            {
                throw;
            }
        }
    }

    private static async Task EnsureStudentProfileAsync(
        EarnMateDbContext db,
        int userId,
        string fullName,
        int collegeId,
        int courseId,
        int semesterId,
        CancellationToken cancellationToken
    )
    {
        var exists = await db.studentProfiles.AsNoTracking()
            .AnyAsync(p => p.UserId == userId, cancellationToken);
        if (exists)
        {
            return;
        }

        var profile = new StudentProfile
        {
            UserId = userId,
            FullName = fullName,
            CollegeId = collegeId,
            CourseId = courseId,
            SemesterId = semesterId,
        };
        db.studentProfiles.Add(profile);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.Entry(profile).State = EntityState.Detached;
            if (
                !await db.studentProfiles.AsNoTracking()
                    .AnyAsync(p => p.UserId == userId, cancellationToken)
            )
            {
                throw;
            }
        }
    }

    private static async Task<int> EnsureSeedShiftAsync(
        EarnMateDbContext db,
        int employerUserId,
        int hourlyRateId,
        CancellationToken cancellationToken
    )
    {
        var existing = await db.Shifts.AsNoTracking()
            .Where(s =>
                s.EmployerUserId == employerUserId && s.FloorStation == SeedFloorStation
            )
            .OrderBy(s => s.Id)
            .Select(s => s.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (existing != 0)
        {
            return existing;
        }

        var start = DateTime.UtcNow.AddDays(30);
        var shift = new Shift
        {
            EmployerUserId = employerUserId,
            CustomRoleName = "P9 Seed Role",
            StudentsNeeded = 2,
            FloorStation = SeedFloorStation,
            StartsAt = start,
            EndsAt = start.AddHours(4),
            IsUrgent = false,
            HourlyRateId = hourlyRateId,
            RadiusKm = 5,
            Status = ShiftStatus.Draft,
            EscrowAmount = 300m,
            CreatedAt = DateTime.UtcNow,
        };
        db.Shifts.Add(shift);
        await db.SaveChangesAsync(cancellationToken);
        return shift.Id;
    }
}
