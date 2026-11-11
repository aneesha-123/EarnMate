/*
  EarnMate – seed 10 published shifts for the demo employer
  ---------------------------------------------------------
  Adds:
    5 jobs for today
    5 jobs for tomorrow

  Requires:
    - Employer user (default: employer@earnmate.test from SeedDemoUsers.sql)
    - Master data: ShiftRoles, HourlyRates, Skills

  Run:
    sqlcmd -S localhost -d EarnMate -E -C -i Backend\sql\SeedDemoShifts.sql
*/

USE EarnMate;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

DECLARE @EmployerEmail nvarchar(255) = N'employer@earnmate.test';
DECLARE @EmployerUserId int =
(
    SELECT TOP (1) u.Id
    FROM dbo.Users AS u
    INNER JOIN dbo.Roles AS r ON r.Id = u.RoleId
    WHERE u.Email = @EmployerEmail
      AND r.Name = N'Employer'
    ORDER BY u.Id
);

IF @EmployerUserId IS NULL
    THROW 50010, 'Demo employer not found. Run SeedDemoUsers.sql first (employer@earnmate.test).', 1;

DECLARE @Role1 int = (SELECT TOP (1) Id FROM dbo.ShiftRoles ORDER BY Id);
DECLARE @Role2 int = (SELECT Id FROM dbo.ShiftRoles ORDER BY Id OFFSET 1 ROWS FETCH NEXT 1 ROWS ONLY);
DECLARE @Role3 int = (SELECT Id FROM dbo.ShiftRoles ORDER BY Id OFFSET 2 ROWS FETCH NEXT 1 ROWS ONLY);
DECLARE @Role4 int = (SELECT Id FROM dbo.ShiftRoles ORDER BY Id OFFSET 3 ROWS FETCH NEXT 1 ROWS ONLY);
DECLARE @Role5 int = (SELECT Id FROM dbo.ShiftRoles ORDER BY Id OFFSET 4 ROWS FETCH NEXT 1 ROWS ONLY);

DECLARE @Rate1 int = (SELECT TOP (1) Id FROM dbo.HourlyRates ORDER BY Id);
DECLARE @Rate2 int = (SELECT Id FROM dbo.HourlyRates ORDER BY Id OFFSET 1 ROWS FETCH NEXT 1 ROWS ONLY);
DECLARE @Rate3 int = (SELECT Id FROM dbo.HourlyRates ORDER BY Id OFFSET 2 ROWS FETCH NEXT 1 ROWS ONLY);

DECLARE @Skill1 int = (SELECT TOP (1) Id FROM dbo.Skills ORDER BY Id);
DECLARE @Skill2 int = (SELECT Id FROM dbo.Skills ORDER BY Id OFFSET 1 ROWS FETCH NEXT 1 ROWS ONLY);
DECLARE @Skill3 int = (SELECT Id FROM dbo.Skills ORDER BY Id OFFSET 2 ROWS FETCH NEXT 1 ROWS ONLY);

IF @Role1 IS NULL OR @Rate1 IS NULL OR @Skill1 IS NULL
    THROW 50011, 'Shift master data missing (ShiftRoles / HourlyRates / Skills).', 1;

SET @Role2 = COALESCE(@Role2, @Role1);
SET @Role3 = COALESCE(@Role3, @Role1);
SET @Role4 = COALESCE(@Role4, @Role1);
SET @Role5 = COALESCE(@Role5, @Role1);
SET @Rate2 = COALESCE(@Rate2, @Rate1);
SET @Rate3 = COALESCE(@Rate3, @Rate1);
SET @Skill2 = COALESCE(@Skill2, @Skill1);
SET @Skill3 = COALESCE(@Skill3, @Skill1);

/* Shop wall-clock dates in IST */
DECLARE @NowIst datetime2 =
    CAST(CAST(SYSUTCDATETIME() AS datetimeoffset) AT TIME ZONE 'India Standard Time' AS datetime2);
DECLARE @Today date = CAST(@NowIst AS date);
DECLARE @Tomorrow date = DATEADD(day, 1, @Today);
DECLARE @CreatedAt datetime2 = SYSUTCDATETIME();

DECLARE @Jobs TABLE
(
    DayOffset tinyint NOT NULL,          -- 0 = today, 1 = tomorrow
    StartHour tinyint NOT NULL,
    StartMinute tinyint NOT NULL,
    EndHour tinyint NOT NULL,
    EndMinute tinyint NOT NULL,
    ShiftRoleId int NOT NULL,
    HourlyRateId int NOT NULL,
    StudentsNeeded int NOT NULL,
    FloorStation nvarchar(200) NOT NULL,
    IsUrgent bit NOT NULL,
    SkillA int NOT NULL,
    SkillB int NULL
);

INSERT INTO @Jobs
(
    DayOffset, StartHour, StartMinute, EndHour, EndMinute,
    ShiftRoleId, HourlyRateId, StudentsNeeded, FloorStation, IsUrgent, SkillA, SkillB
)
VALUES
    /* Today – 5 jobs */
    (0,  9,  0, 13,  0, @Role1, @Rate1, 1, N'Floor Bar',           0, @Skill1, @Skill3),
    (0, 10,  0, 14,  0, @Role2, @Rate2, 1, N'POS Counter',         0, @Skill2, NULL),
    (0, 14,  0, 18,  0, @Role3, @Rate2, 2, N'Kitchen Prep',        0, @Skill3, @Skill1),
    (0, 16, 30, 20, 30, @Role1, @Rate3, 2, N'Floor Bar & Pour-over', 1, @Skill1, @Skill2),
    (0, 18,  0, 22,  0, @Role4, @Rate3, 1, N'Rush Support',        1, @Skill3, NULL),

    /* Tomorrow – 5 jobs */
    (1,  8,  0, 12,  0, @Role5, @Rate1, 1, N'Stock Room',          0, @Skill3, NULL),
    (1,  9, 30, 13, 30, @Role1, @Rate2, 2, N'Floor Bar',           0, @Skill1, @Skill3),
    (1, 13,  0, 17,  0, @Role2, @Rate2, 1, N'POS Counter',         0, @Skill2, @Skill3),
    (1, 15,  0, 19,  0, @Role3, @Rate3, 2, N'Kitchen Prep',        0, @Skill1, NULL),
    (1, 17,  0, 21,  0, @Role4, @Rate3, 1, N'Evening Rush',        1, @Skill2, @Skill1);

DECLARE
    @DayOffset tinyint,
    @StartHour tinyint,
    @StartMinute tinyint,
    @EndHour tinyint,
    @EndMinute tinyint,
    @ShiftRoleId int,
    @HourlyRateId int,
    @StudentsNeeded int,
    @FloorStation nvarchar(200),
    @IsUrgent bit,
    @SkillA int,
    @SkillB int,
    @StartsAt datetime2,
    @EndsAt datetime2,
    @Hours decimal(10, 2),
    @RateAmount decimal(18, 2),
    @EscrowAmount decimal(18, 2),
    @ShiftId int,
    @JobDate date;

DECLARE job_cursor CURSOR LOCAL FAST_FORWARD FOR
    SELECT
        DayOffset, StartHour, StartMinute, EndHour, EndMinute,
        ShiftRoleId, HourlyRateId, StudentsNeeded, FloorStation, IsUrgent, SkillA, SkillB
    FROM @Jobs
    ORDER BY DayOffset, StartHour, StartMinute;

OPEN job_cursor;
FETCH NEXT FROM job_cursor INTO
    @DayOffset, @StartHour, @StartMinute, @EndHour, @EndMinute,
    @ShiftRoleId, @HourlyRateId, @StudentsNeeded, @FloorStation, @IsUrgent, @SkillA, @SkillB;

WHILE @@FETCH_STATUS = 0
BEGIN
    SET @JobDate = CASE WHEN @DayOffset = 0 THEN @Today ELSE @Tomorrow END;
    SET @StartsAt = DATETIME2FROMPARTS(
        YEAR(@JobDate), MONTH(@JobDate), DAY(@JobDate),
        @StartHour, @StartMinute, 0, 0, 0
    );
    SET @EndsAt = DATETIME2FROMPARTS(
        YEAR(@JobDate), MONTH(@JobDate), DAY(@JobDate),
        @EndHour, @EndMinute, 0, 0, 0
    );

    SET @Hours = CAST(DATEDIFF(MINUTE, @StartsAt, @EndsAt) AS decimal(10, 2)) / 60.0;
    SET @RateAmount = (SELECT Amount FROM dbo.HourlyRates WHERE Id = @HourlyRateId);
    SET @EscrowAmount = ROUND(@Hours * @RateAmount * @StudentsNeeded, 2);

    INSERT INTO dbo.[Shift]
    (
        EmployerUserId,
        ShiftRoleId,
        CustomRoleName,
        StudentsNeeded,
        FloorStation,
        StartsAt,
        EndsAt,
        IsUrgent,
        HourlyRateId,
        RadiusKm,
        Status,
        CreatedAt,
        EscrowAmount,
        PublishedAt
    )
    VALUES
    (
        @EmployerUserId,
        @ShiftRoleId,
        NULL,
        @StudentsNeeded,
        @FloorStation,
        @StartsAt,
        @EndsAt,
        @IsUrgent,
        @HourlyRateId,
        2.0,
        2,              -- Published
        @CreatedAt,
        @EscrowAmount,
        @CreatedAt
    );

    SET @ShiftId = SCOPE_IDENTITY();

    INSERT INTO dbo.ShiftSkill (ShiftId, SkillId) VALUES (@ShiftId, @SkillA);
    IF @SkillB IS NOT NULL AND @SkillB <> @SkillA
        INSERT INTO dbo.ShiftSkill (ShiftId, SkillId) VALUES (@ShiftId, @SkillB);

    FETCH NEXT FROM job_cursor INTO
        @DayOffset, @StartHour, @StartMinute, @EndHour, @EndMinute,
        @ShiftRoleId, @HourlyRateId, @StudentsNeeded, @FloorStation, @IsUrgent, @SkillA, @SkillB;
END

CLOSE job_cursor;
DEALLOCATE job_cursor;

COMMIT TRANSACTION;
GO

/* Verify */
DECLARE @Today date =
    CAST(CAST(CAST(SYSUTCDATETIME() AS datetimeoffset) AT TIME ZONE 'India Standard Time' AS datetime2) AS date);
DECLARE @Tomorrow date = DATEADD(day, 1, @Today);

SELECT
    s.Id,
    COALESCE(r.Name, s.CustomRoleName) AS RoleName,
    s.FloorStation,
    s.StartsAt,
    s.EndsAt,
    s.StudentsNeeded,
    s.EscrowAmount,
    CASE WHEN CAST(s.StartsAt AS date) = @Today THEN N'Today' ELSE N'Tomorrow' END AS DayLabel
FROM dbo.[Shift] AS s
LEFT JOIN dbo.ShiftRoles AS r ON r.Id = s.ShiftRoleId
WHERE CAST(s.StartsAt AS date) IN (@Today, @Tomorrow)
ORDER BY s.StartsAt, s.Id;

SELECT
    SUM(CASE WHEN CAST(StartsAt AS date) = @Today THEN 1 ELSE 0 END) AS JobsToday,
    SUM(CASE WHEN CAST(StartsAt AS date) = @Tomorrow THEN 1 ELSE 0 END) AS JobsTomorrow
FROM dbo.[Shift]
WHERE CAST(StartsAt AS date) IN (@Today, @Tomorrow);
GO
