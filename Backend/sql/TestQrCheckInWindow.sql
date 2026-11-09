/*
  EarnMate – QR check-in / check-out test helpers

  Check-in is allowed only:
    StartsAt - 30 minutes  →  EndsAt + 60 minutes

  The roster row you showed (Kitchen / Prep Assistant, Mon 2 Nov 11:00–15:00)
  is outside that window on 7 Nov, so scans return expired even after Regenerate QR.

  Run in SSMS or:
    sqlcmd -S localhost -d EarnMate -E -C -i "D:\brocamp\Modules\Project1\EarnMate\Backend\sql\TestQrCheckInWindow.sql"
*/

SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;

------------------------------------------------------------
-- 1) Pick the hire you want to test (defaults = screenshot row)
------------------------------------------------------------
DECLARE @ApplicationId int = 1;   -- Sneha · Kitchen / Prep Assistant (Shift 1)
DECLARE @ShiftId       int = 1;

-- Confirm the row
SELECT
    a.Id AS ApplicationId,
    sp.FullName,
    s.Id AS ShiftId,
    COALESCE(role.Name, s.CustomRoleName, N'Shift') AS ShiftTitle,
    s.StartsAt,
    s.EndsAt,
    att.CheckedInAt,
    att.CheckedOutAt
FROM dbo.ShiftApplication AS a
INNER JOIN dbo.Shift AS s ON s.Id = a.ShiftId
INNER JOIN dbo.StudentProfile AS sp ON sp.UserId = a.StudentUserId
LEFT JOIN dbo.ShiftRoles AS role ON role.Id = s.ShiftRoleId
LEFT JOIN dbo.ShiftAttendance AS att ON att.ApplicationId = a.Id
WHERE a.Id = @ApplicationId;

------------------------------------------------------------
-- 2) Move the SHIFT into the live check-in window (for Scan QR)
--    Starts ~15 minutes ago, ends in ~3 hours 45 minutes.
------------------------------------------------------------
UPDATE dbo.Shift
SET
    StartsAt = DATEADD(MINUTE, -15, SYSUTCDATETIME()),
    EndsAt   = DATEADD(MINUTE, 225, SYSUTCDATETIME())
WHERE Id = @ShiftId;

------------------------------------------------------------
-- 3) Clear attendance so status goes back to Not Arrived
--    (needed before a fresh check-in scan)
------------------------------------------------------------
DELETE FROM dbo.ShiftAttendance
WHERE ApplicationId = @ApplicationId;

PRINT 'Shift moved into the live check-in window. Attendance cleared.';
PRINT 'Refresh Weekly Roster, open the student QR, then Scan Student QR.';

SELECT
    a.Id AS ApplicationId,
    sp.FullName,
    s.Id AS ShiftId,
    COALESCE(role.Name, s.CustomRoleName, N'Shift') AS ShiftTitle,
    s.StartsAt,
    s.EndsAt,
    DATEADD(MINUTE, -30, s.StartsAt) AS CheckInWindowOpens,
    DATEADD(MINUTE,  60, s.EndsAt)   AS CheckInWindowCloses,
    att.CheckedInAt,
    att.CheckedOutAt
FROM dbo.ShiftApplication AS a
INNER JOIN dbo.Shift AS s ON s.Id = a.ShiftId
INNER JOIN dbo.StudentProfile AS sp ON sp.UserId = a.StudentUserId
LEFT JOIN dbo.ShiftRoles AS role ON role.Id = s.ShiftRoleId
LEFT JOIN dbo.ShiftAttendance AS att ON att.ApplicationId = a.Id
WHERE a.Id = @ApplicationId;

------------------------------------------------------------
-- 4) OPTIONAL – manually set check-in / check-out times
--    Uncomment ONE block below if you want to fake attendance
--    without scanning.
------------------------------------------------------------

/*
-- Fake Checked In only
DECLARE @EmployerUserId int =
(
    SELECT TOP (1) s.EmployerUserId
    FROM dbo.ShiftApplication AS a
    INNER JOIN dbo.Shift AS s ON s.Id = a.ShiftId
    WHERE a.Id = @ApplicationId
);
DECLARE @StudentUserId int =
(
    SELECT StudentUserId FROM dbo.ShiftApplication WHERE Id = @ApplicationId
);

MERGE dbo.ShiftAttendance AS target
USING (SELECT @ApplicationId AS ApplicationId) AS src
ON target.ApplicationId = src.ApplicationId
WHEN MATCHED THEN
    UPDATE SET
        CheckedInAt = DATEADD(MINUTE, -10, SYSUTCDATETIME()),
        CheckedOutAt = NULL,
        CheckedInByUserId = @EmployerUserId,
        CheckedOutByUserId = NULL
WHEN NOT MATCHED THEN
    INSERT (EmployerUserId, StudentUserId, ShiftId, ApplicationId, CheckedInAt, CheckedOutAt, CheckedInByUserId, CreatedAt)
    VALUES (@EmployerUserId, @StudentUserId, @ShiftId, @ApplicationId,
            DATEADD(MINUTE, -10, SYSUTCDATETIME()), NULL, @EmployerUserId, SYSUTCDATETIME());
*/

/*
-- Fake Checked Out (full attendance)
DECLARE @EmployerUserId2 int =
(
    SELECT TOP (1) s.EmployerUserId
    FROM dbo.ShiftApplication AS a
    INNER JOIN dbo.Shift AS s ON s.Id = a.ShiftId
    WHERE a.Id = @ApplicationId
);
DECLARE @StudentUserId2 int =
(
    SELECT StudentUserId FROM dbo.ShiftApplication WHERE Id = @ApplicationId
);

MERGE dbo.ShiftAttendance AS target
USING (SELECT @ApplicationId AS ApplicationId) AS src
ON target.ApplicationId = src.ApplicationId
WHEN MATCHED THEN
    UPDATE SET
        CheckedInAt = DATEADD(MINUTE, -120, SYSUTCDATETIME()),
        CheckedOutAt = DATEADD(MINUTE, -5, SYSUTCDATETIME()),
        CheckedInByUserId = @EmployerUserId2,
        CheckedOutByUserId = @EmployerUserId2
WHEN NOT MATCHED THEN
    INSERT (EmployerUserId, StudentUserId, ShiftId, ApplicationId, CheckedInAt, CheckedOutAt, CheckedInByUserId, CheckedOutByUserId, CreatedAt)
    VALUES (@EmployerUserId2, @StudentUserId2, @ShiftId, @ApplicationId,
            DATEADD(MINUTE, -120, SYSUTCDATETIME()),
            DATEADD(MINUTE, -5, SYSUTCDATETIME()),
            @EmployerUserId2, @EmployerUserId2, SYSUTCDATETIME());
*/
