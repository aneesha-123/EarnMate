/*
  EarnMate – combined SQL scripts
  Database: EarnMate
  Includes: PasswordReset (forgot password), AcceptedAt + OfferAccept, StudentApplicationList
*/

USE EarnMate;
GO

/* ---------- Password reset table ---------- */
IF OBJECT_ID(N'dbo.PasswordReset', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PasswordReset
    (
        Id int IDENTITY(1, 1) NOT NULL CONSTRAINT PK_PasswordReset PRIMARY KEY,
        UserId int NOT NULL,
        CodeHash nvarchar(64) NOT NULL,
        ResetTokenHash nvarchar(64) NULL,
        CodeVerified bit NOT NULL CONSTRAINT DF_PasswordReset_CodeVerified DEFAULT (0),
        AttemptCount int NOT NULL CONSTRAINT DF_PasswordReset_AttemptCount DEFAULT (0),
        ExpiresAt datetime2 NOT NULL,
        CreateAt datetime2 NOT NULL CONSTRAINT DF_PasswordReset_CreateAt DEFAULT (SYSUTCDATETIME()),
        UsedAt datetime2 NULL,
        CONSTRAINT FK_PasswordReset_Users_UserId
            FOREIGN KEY (UserId) REFERENCES dbo.Users (Id) ON DELETE CASCADE
    );

    CREATE INDEX IX_PasswordReset_UserId ON dbo.PasswordReset (UserId);
    CREATE INDEX IX_PasswordReset_ResetTokenHash ON dbo.PasswordReset (ResetTokenHash);
END
GO

/* ---------- Student accept offer column ---------- */
IF COL_LENGTH('dbo.ShiftApplication', 'AcceptedAt') IS NULL
BEGIN
    ALTER TABLE dbo.ShiftApplication ADD AcceptedAt datetime2 NULL;
END
GO

/* ---------- OfferAccept ---------- */
CREATE OR ALTER PROCEDURE dbo.OfferAccept
    @StudentUserId int,
    @ApplicationId int
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS
    (
        SELECT 1
        FROM dbo.ShiftApplication
        WHERE Id = @ApplicationId
          AND StudentUserId = @StudentUserId
    )
    BEGIN
        SELECT 0 AS Updated;
        RETURN;
    END

    IF EXISTS
    (
        SELECT 1
        FROM dbo.ShiftApplication
        WHERE Id = @ApplicationId
          AND StudentUserId = @StudentUserId
          AND Status <> 6
    )
    BEGIN
        SELECT 2 AS Updated;
        RETURN;
    END

    IF EXISTS
    (
        SELECT 1
        FROM dbo.ShiftApplication
        WHERE Id = @ApplicationId
          AND StudentUserId = @StudentUserId
          AND AcceptedAt IS NOT NULL
    )
    BEGIN
        SELECT 3 AS Updated;
        RETURN;
    END

    UPDATE dbo.ShiftApplication
    SET AcceptedAt = SYSUTCDATETIME()
    WHERE Id = @ApplicationId
      AND StudentUserId = @StudentUserId
      AND Status = 6
      AND AcceptedAt IS NULL;

    SELECT 1 AS Updated;
END
GO

/* ---------- StudentApplicationList ---------- */
CREATE OR ALTER PROCEDURE dbo.StudentApplicationList
    @StudentUserId int,
    @Status nvarchar(20) = NULL,
    @Keyword nvarchar(200) = NULL,
    @Page int = 1,
    @PageSize int = 5
AS
BEGIN
    SET NOCOUNT ON;

    IF @Page < 1 SET @Page = 1;
    IF @PageSize < 1 OR @PageSize > 50 SET @PageSize = 5;

    IF @Status = N'' SET @Status = NULL;
    IF @Keyword = N'' SET @Keyword = NULL;

    DECLARE @StatusKey nvarchar(20) = LOWER(LTRIM(RTRIM(@Status)));

    ;WITH Filtered AS
    (
        SELECT
            a.Id,
            a.ShiftId,
            COALESCE(role.Name, s.CustomRoleName) AS RoleName,
            ep.BusinessName,
            hub.Name AS HubName,
            category.Name AS CategoryName,
            s.FloorStation,
            s.StartsAt,
            s.EndsAt,
            rate.Amount AS HourlyRateAmount,
            s.EscrowAmount,
            s.RadiusKm,
            skills.SkillNames,
            CASE a.Status
                WHEN 1 THEN N'review'
                WHEN 2 THEN N'shortlisted'
                WHEN 3 THEN N'interview'
                WHEN 4 THEN N'hired'
                WHEN 5 THEN N'declined'
                WHEN 6 THEN N'offered'
            END AS StatusName,
            a.Note,
            a.CreatedAt AS AppliedAt,
            a.OfferedAt,
            a.AcceptedAt,
            a.HiredAt
        FROM dbo.ShiftApplication AS a
        INNER JOIN dbo.Shift AS s
            ON s.Id = a.ShiftId
        INNER JOIN dbo.EmployerProfile AS ep
            ON ep.UserId = s.EmployerUserId
        INNER JOIN dbo.Hubs AS hub
            ON hub.Id = ep.HubId
        INNER JOIN dbo.BusinessCategories AS category
            ON category.Id = ep.BusinessCategoryId
        INNER JOIN dbo.HourlyRates AS rate
            ON rate.Id = s.HourlyRateId
        LEFT JOIN dbo.ShiftRoles AS role
            ON role.Id = s.ShiftRoleId
        OUTER APPLY
        (
            SELECT STRING_AGG(sk.Name, N', ') WITHIN GROUP (ORDER BY sk.Id) AS SkillNames
            FROM dbo.ShiftSkill AS link
            INNER JOIN dbo.Skills AS sk
                ON sk.Id = link.SkillId
            WHERE link.ShiftId = s.Id
        ) AS skills
        WHERE a.StudentUserId = @StudentUserId
          AND
          (
              @Keyword IS NULL
              OR COALESCE(role.Name, s.CustomRoleName) LIKE N'%' + @Keyword + N'%'
              OR ep.BusinessName LIKE N'%' + @Keyword + N'%'
              OR hub.Name LIKE N'%' + @Keyword + N'%'
          )
          AND
          (
              (@StatusKey IS NULL AND a.Status <> 5)
              OR (@StatusKey = N'review' AND a.Status IN (1, 2))
              OR (@StatusKey = N'shortlisted' AND a.Status = 2)
              OR (@StatusKey = N'interview' AND a.Status = 3)
              OR (@StatusKey = N'offered' AND a.Status = 6)
              OR (@StatusKey = N'hired' AND a.Status = 4)
              OR (@StatusKey = N'archived' AND a.Status = 5)
              OR (@StatusKey = N'declined' AND a.Status = 5)
          )
    )
    SELECT
        Id,
        ShiftId,
        RoleName,
        BusinessName,
        HubName,
        CategoryName,
        FloorStation,
        StartsAt,
        EndsAt,
        HourlyRateAmount,
        EscrowAmount,
        RadiusKm,
        SkillNames,
        StatusName,
        Note,
        AppliedAt,
        OfferedAt,
        AcceptedAt,
        HiredAt,
        COUNT(*) OVER() AS TotalCount
    FROM Filtered
    ORDER BY AppliedAt DESC, Id DESC
    OFFSET (@Page - 1) * @PageSize ROWS
    FETCH NEXT @PageSize ROWS ONLY;
END
GO

SELECT OBJECT_ID(N'dbo.PasswordReset', N'U') AS PasswordResetTable;
SELECT OBJECT_ID(N'dbo.OfferAccept', N'P') AS OfferAcceptProc;
SELECT OBJECT_ID(N'dbo.StudentApplicationList', N'P') AS StudentApplicationListProc;
SELECT COL_LENGTH('dbo.ShiftApplication', 'AcceptedAt') AS AcceptedAtLen;
GO
