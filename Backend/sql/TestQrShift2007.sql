/*
  Move Shift Id = 2007 into the live QR check-in window.

  Window rule:
    StartsAt - 30 minutes  →  EndsAt + 60 minutes

  Current row (from your grid):
    StartsAt = 2026-11-08 11:00
    EndsAt   = 2026-11-08 15:00
    No hired application yet on this shift.

  Run:
    sqlcmd -S localhost -d EarnMate -E -C -i "D:\brocamp\Modules\Project1\EarnMate\Backend\sql\TestQrShift2007.sql"
*/

SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;

DECLARE @ShiftId int = 2007;

-- Before
SELECT Id, EmployerUserId, StartsAt, EndsAt, Status, PublishedAt
FROM dbo.Shift
WHERE Id = @ShiftId;

-- Put shift in the live window: started 15 min ago, ends in ~3h45m
UPDATE dbo.Shift
SET
    StartsAt = DATEADD(MINUTE, -15, SYSUTCDATETIME()),
    EndsAt   = DATEADD(MINUTE, 225, SYSUTCDATETIME())
WHERE Id = @ShiftId;

-- After + check-in window
SELECT
    Id AS ShiftId,
    StartsAt,
    EndsAt,
    DATEADD(MINUTE, -30, StartsAt) AS CheckInWindowOpens,
    DATEADD(MINUTE,  60, EndsAt)   AS CheckInWindowCloses
FROM dbo.Shift
WHERE Id = @ShiftId;

-- Hired students on this shift (needed before Scan QR works)
SELECT
    a.Id AS ApplicationId,
    sp.FullName,
    a.Status,
    a.HiredAt,
    att.CheckedInAt,
    att.CheckedOutAt,
    CASE WHEN code.Id IS NULL THEN 0 ELSE 1 END AS HasQr
FROM dbo.ShiftApplication AS a
INNER JOIN dbo.StudentProfile AS sp ON sp.UserId = a.StudentUserId
LEFT JOIN dbo.ShiftAttendance AS att ON att.ApplicationId = a.Id
LEFT JOIN dbo.ShiftCheckInCode AS code ON code.ApplicationId = a.Id
WHERE a.ShiftId = @ShiftId
  AND a.Status = 4
  AND a.HiredAt IS NOT NULL;

PRINT 'Shift 2007 times updated.';
PRINT 'If no hired rows above: hire a student on this shift, Generate/Regenerate QR, then Scan Student QR.';
