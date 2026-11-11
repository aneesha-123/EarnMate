/*
  EarnMate – reset transactional data and seed demo users
  -------------------------------------------------------
  Keeps master data:
    Roles, Colleges, Courses, Semesters,
    BusinessCategories, Hubs, ShiftRoles, Skills, HourlyRates,
    __EFMigrationsHistory

  Clears:
    ShiftAttendance, ShiftCheckInCode, ShiftSkill, ShiftApplication, Shift,
    PasswordReset, RefreshToken, StudentProfile, EmployerProfile, Users

  Seeds:
    10 students  (RoleId = 1)
    1 employer   (RoleId = 2)

  Login password for all seeded accounts: Password@123
  (ASP.NET Identity V3 hash below)

  Run:
    sqlcmd -S localhost -d EarnMate -E -C -i Backend\sql\SeedDemoUsers.sql
*/

USE EarnMate;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

/* ---------- 1) Clear transactional tables (FK-safe order) ---------- */
DELETE FROM dbo.ShiftAttendance;
DELETE FROM dbo.ShiftCheckInCode;
DELETE FROM dbo.ShiftSkill;
DELETE FROM dbo.ShiftApplication;
DELETE FROM dbo.[Shift];
DELETE FROM dbo.PasswordReset;
DELETE FROM dbo.RefreshToken;
DELETE FROM dbo.StudentProfile;
DELETE FROM dbo.EmployerProfile;
DELETE FROM dbo.Users;

/* Reseed identities so demo ids start cleanly */
IF IDENT_CURRENT('dbo.ShiftAttendance') IS NOT NULL DBCC CHECKIDENT ('dbo.ShiftAttendance', RESEED, 0);
IF IDENT_CURRENT('dbo.ShiftCheckInCode') IS NOT NULL DBCC CHECKIDENT ('dbo.ShiftCheckInCode', RESEED, 0);
IF IDENT_CURRENT('dbo.ShiftApplication') IS NOT NULL DBCC CHECKIDENT ('dbo.ShiftApplication', RESEED, 0);
IF IDENT_CURRENT('dbo.Shift') IS NOT NULL DBCC CHECKIDENT ('dbo.Shift', RESEED, 0);
IF IDENT_CURRENT('dbo.PasswordReset') IS NOT NULL DBCC CHECKIDENT ('dbo.PasswordReset', RESEED, 0);
IF IDENT_CURRENT('dbo.RefreshToken') IS NOT NULL DBCC CHECKIDENT ('dbo.RefreshToken', RESEED, 0);
IF IDENT_CURRENT('dbo.Users') IS NOT NULL DBCC CHECKIDENT ('dbo.Users', RESEED, 0);

/* ---------- 2) Resolve required master ids ---------- */
DECLARE @StudentRoleId int = (SELECT TOP (1) Id FROM dbo.Roles WHERE Name = N'Student' ORDER BY Id);
DECLARE @EmployerRoleId int = (SELECT TOP (1) Id FROM dbo.Roles WHERE Name = N'Employer' ORDER BY Id);

DECLARE @CollegeId int = (SELECT TOP (1) Id FROM dbo.Colleges ORDER BY Id);
DECLARE @CourseId int = (SELECT TOP (1) Id FROM dbo.Courses ORDER BY Id);
DECLARE @SemesterId int = (SELECT TOP (1) Id FROM dbo.Semesters ORDER BY Id);
DECLARE @BusinessCategoryId int = (SELECT TOP (1) Id FROM dbo.BusinessCategories ORDER BY Id);
DECLARE @HubId int = (SELECT TOP (1) Id FROM dbo.Hubs ORDER BY Id);

IF @StudentRoleId IS NULL OR @EmployerRoleId IS NULL
    THROW 50001, 'Roles master data missing (Student/Employer).', 1;
IF @CollegeId IS NULL OR @CourseId IS NULL OR @SemesterId IS NULL
    THROW 50002, 'Student master data missing (Colleges/Courses/Semesters).', 1;
IF @BusinessCategoryId IS NULL OR @HubId IS NULL
    THROW 50003, 'Employer master data missing (BusinessCategories/Hubs).', 1;

DECLARE @PasswordHash nvarchar(225) =
    N'AQAAAAEAACcQAAAAEBHdS3VHEyAJdcgyTcYL8pz/fHtEwLmwlEZ1+9SIwS9WGD9rKght+W1MzOhZKRIvxA==';
DECLARE @Now datetime2 = SYSUTCDATETIME();

/* ---------- 3) Insert 10 students ---------- */
DECLARE @Students TABLE
(
    Email nvarchar(255) NOT NULL,
    PhoneE164 nvarchar(20) NOT NULL,
    FullName nvarchar(150) NOT NULL
);

INSERT INTO @Students (Email, PhoneE164, FullName)
VALUES
    (N'student01@earnmate.test', N'+919800000001', N'Aarav Sharma'),
    (N'student02@earnmate.test', N'+919800000002', N'Isha Patel'),
    (N'student03@earnmate.test', N'+919800000003', N'Rohan Mehta'),
    (N'student04@earnmate.test', N'+919800000004', N'Ananya Iyer'),
    (N'student05@earnmate.test', N'+919800000005', N'Kabir Singh'),
    (N'student06@earnmate.test', N'+919800000006', N'Meera Nair'),
    (N'student07@earnmate.test', N'+919800000007', N'Vivaan Reddy'),
    (N'student08@earnmate.test', N'+919800000008', N'Diya Kapoor'),
    (N'student09@earnmate.test', N'+919800000009', N'Arjun Desai'),
    (N'student10@earnmate.test', N'+919800000010', N'Sneha Joshi');

DECLARE @Email nvarchar(255);
DECLARE @Phone nvarchar(20);
DECLARE @FullName nvarchar(150);
DECLARE @UserId int;

DECLARE student_cursor CURSOR LOCAL FAST_FORWARD FOR
    SELECT Email, PhoneE164, FullName FROM @Students ORDER BY Email;

OPEN student_cursor;
FETCH NEXT FROM student_cursor INTO @Email, @Phone, @FullName;

WHILE @@FETCH_STATUS = 0
BEGIN
    INSERT INTO dbo.Users (RoleId, Email, PhoneE164, PasswordHash, Locale, IsActive, LastLoginAt, CreatedAt, UpdatedAt)
    VALUES (@StudentRoleId, @Email, @Phone, @PasswordHash, N'en', 1, NULL, @Now, @Now);

    SET @UserId = SCOPE_IDENTITY();

    INSERT INTO dbo.StudentProfile (UserId, FullName, CollegeId, CourseId, SemesterId)
    VALUES (@UserId, @FullName, @CollegeId, @CourseId, @SemesterId);

    FETCH NEXT FROM student_cursor INTO @Email, @Phone, @FullName;
END

CLOSE student_cursor;
DEALLOCATE student_cursor;

/* ---------- 4) Insert 1 employer ---------- */
INSERT INTO dbo.Users (RoleId, Email, PhoneE164, PasswordHash, Locale, IsActive, LastLoginAt, CreatedAt, UpdatedAt)
VALUES (@EmployerRoleId, N'employer@earnmate.test', N'+919811100001', @PasswordHash, N'en', 1, NULL, @Now, @Now);

SET @UserId = SCOPE_IDENTITY();

INSERT INTO dbo.EmployerProfile (UserId, BusinessName, BusinessCategoryId, HubId, PanNumber, OwnerName, AcceptedTerms)
VALUES (@UserId, N'Karma Cafe', @BusinessCategoryId, @HubId, N'ABCDE1234', N'Karma Owner', 1);

COMMIT TRANSACTION;
GO

/* ---------- 5) Verify ---------- */
SELECT u.Id, r.Name AS RoleName, u.Email, u.PhoneE164, sp.FullName AS StudentName, ep.BusinessName, ep.OwnerName
FROM dbo.Users AS u
INNER JOIN dbo.Roles AS r ON r.Id = u.RoleId
LEFT JOIN dbo.StudentProfile AS sp ON sp.UserId = u.Id
LEFT JOIN dbo.EmployerProfile AS ep ON ep.UserId = u.Id
ORDER BY r.Name, u.Id;

SELECT
    (SELECT COUNT(*) FROM dbo.Users WHERE RoleId = (SELECT Id FROM dbo.Roles WHERE Name = N'Student')) AS StudentUsers,
    (SELECT COUNT(*) FROM dbo.Users WHERE RoleId = (SELECT Id FROM dbo.Roles WHERE Name = N'Employer')) AS EmployerUsers,
    (SELECT COUNT(*) FROM dbo.StudentProfile) AS StudentProfiles,
    (SELECT COUNT(*) FROM dbo.EmployerProfile) AS EmployerProfiles,
    (SELECT COUNT(*) FROM dbo.Colleges) AS CollegesKept,
    (SELECT COUNT(*) FROM dbo.Roles) AS RolesKept;
GO
