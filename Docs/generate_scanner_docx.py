from pathlib import Path

from docx import Document
from docx.shared import Pt

doc = Document()
style = doc.styles["Normal"]
style.font.name = "Calibri"
style.font.size = Pt(11)


def h1(text: str) -> None:
    doc.add_heading(text, level=1)


def h2(text: str) -> None:
    doc.add_heading(text, level=2)


def h3(text: str) -> None:
    doc.add_heading(text, level=3)


def para(text: str) -> None:
    doc.add_paragraph(text)


def bullet(text: str) -> None:
    doc.add_paragraph(text, style="List Bullet")


def numbered(text: str) -> None:
    doc.add_paragraph(text, style="List Number")


doc.add_heading("EarnMate – Employer QR Scanner Implementation", 0)
subtitle = doc.add_paragraph(
    "UI Scanner Flow, Frontend Wiring, and Corresponding Backend APIs"
)
subtitle.runs[0].italic = True

meta = doc.add_paragraph()
meta.add_run("Project: ").bold = True
meta.add_run("EarnMate (Employer Portal – Weekly Roster)\n")
meta.add_run("Feature: ").bold = True
meta.add_run(
    "Camera QR scan for student check-in / check-out, working hours, and missing check-out approval\n"
)
meta.add_run("Stack: ").bold = True
meta.add_run(
    "React + TypeScript, TanStack Query, html5-qrcode, .NET 8, SQL Server, ShiftAttendance"
)

h1("1. Overview")
para(
    "On the Weekly Roster page, the employer opens Scan Student QR. The browser camera "
    "reads the student’s check-in QR (payload = random token only). The frontend posts that "
    "token to the roster scan API. The backend hashes the token, finds the ShiftCheckInCode "
    "for that employer, and either checks the student in or out."
)
para("End-to-end flow:")
numbered("Employer opens Weekly Roster → clicks Scan Student QR.")
numbered("Browser requests camera permission; html5-qrcode starts the rear camera when available.")
numbered("Scanner decodes QR → raw token string.")
numbered("Frontend POSTs { token } to /api/v1/employer/roster/scan.")
numbered(
    "Backend validates hire lock, time window, and attendance state; records check-in or check-out."
)
numbered(
    "Roster refreshes and shows Check-in time, Check-out time, Total working hours, and Status."
)

h1("2. UI Implementation")

h2("2.1 Page entry – EmployerRosterPage")
para("File: Frontend/src/features/employer/pages/EmployerRosterPage.tsx")
bullet("Route: employer weekly roster (Manage Roster / Weekly Roster).")
bullet('Primary button: “Scan Student QR” opens the camera modal.')
bullet(
    "StudentQrScanner is lazy-loaded so the camera library is not in the initial roster bundle."
)
bullet(
    "ScannerErrorBoundary wraps the modal so a camera crash does not blank the whole roster page."
)
bullet(
    "scanQr mutation (TanStack Query) calls scanStudentQr(token), shows success/error banners, "
    "closes the scanner, and invalidates ['employer-roster']."
)
bullet(
    "approveCheckout mutation calls correctCheckout(applicationId) when NeedsCheckoutCorrection "
    "is true (missing check-out after the scan window closed)."
)

h2("2.2 Camera component – StudentQrScanner")
para("File: Frontend/src/features/employer/components/StudentQrScanner.tsx")
para("Library: html5-qrcode (Html5Qrcode).")
bullet("Props: busy (API in flight), onScan(token), onClose().")
bullet(
    "Unique DOM reader id via useId() to avoid StrictMode / remount collisions "
    "(earnmate-student-qr-reader-…)."
)
bullet("Camera constraint: facingMode environment (rear camera preferred).")
bullet("Scan config: fps 8, qrbox 240×240.")
bullet(
    "On first successful decode: trim token, set handledRef so only one scan fires, "
    "safeStop the camera, then call onScan(token)."
)
bullet(
    "safeStop only stops when state is SCANNING or PAUSED, then clears the reader. "
    "This avoids “Cannot stop, scanner is not running or paused” under React StrictMode."
)
bullet(
    "Permission / hardware errors surface as UI messages "
    "(permission denied, no camera, generic start failure)."
)
bullet("Busy state shows “Checking student in…” while the API call runs.")

h2("2.3 Frontend API client")
para("File: Frontend/src/services/rosterService.ts")
para("Routes: Frontend/src/api/routs.ts → apiRoutes.employer")
bullet("GET roster → /api/v1/employer/roster")
bullet("POST rosterScan → /api/v1/employer/roster/scan")
bullet(
    "POST rosterCorrectCheckout(applicationId) → "
    "/api/v1/employer/roster/{applicationId}/correct-checkout"
)

h3("scanStudentQr(token)")
para("Request body:")
bullet('{ "token": "<decoded QR payload>" }')
para("On success returns result + message. Result fields include:")
bullet("action: CheckIn | CheckOut")
bullet("checkedInAt, checkedOutAt")
bullet("workedMinutes, workedHoursLabel (server-calculated for check-out)")
bullet("attendanceStatus")

h3("correctCheckout(applicationId)")
para(
    "Used when the employer must approve a missing check-out after the QR scan window closed. "
    "Optional checkedOutAt may be sent; if omitted, the server chooses an approved time."
)

h2("2.4 Roster display after scan")
para("Each hired student row shows:")
bullet("Check-in time")
bullet("Check-out time")
bullet("Total working hours (workedHoursLabel from API – not recalculated only in the UI)")
bullet("Attendance status: Not Arrived | Checked In | Checked Out")
bullet(
    "Approve check-out button when needsCheckoutCorrection is true "
    "(checked in, not checked out, and past EndsAt + 60 minutes)."
)

h1("3. Backend APIs")

h2("3.1 Controller")
para("File: Backend/EarnMate.Api/Controllers/EmployerRosterController.cs")
para("Base route: /api/v1/employer/roster")
para("Authorization: [Authorize(Roles = \"Employer\")]")
para("Employer user id is taken from JWT ClaimTypes.NameIdentifier.")

h2("3.2 GET /api/v1/employer/roster")
para("Query: weekStart (optional). Returns weekly hired roster with attendance.")
para("Response student fields used by the scanner UI:")
bullet("checkedInAt, checkedOutAt")
bullet("workedMinutes, workedHoursLabel")
bullet("attendanceStatus")
bullet("needsCheckoutCorrection")
bullet("hasQr")

h2("3.3 POST /api/v1/employer/roster/scan")
para("Purpose: same QR token for check-in (first scan) and check-out (second scan).")
para("Request:")
bullet('{ "token": "string" }')
para("Service: EmployerRosterService.CheckInFromQrAsync")
para("Repository: GetScanContextByTokenHashAsync + RecordCheckInAsync / RecordCheckOutAsync")

h3("Validation steps (order)")
numbered("Reject empty token → Invalid QR code.")
numbered(
    "Hash token (SHA-256 via RefreshTokenFactory.Hash) and load ShiftCheckInCode for this employer."
)
numbered("Unknown / foreign token → Invalid QR code.")
numbered("Code student must match application student → Invalid.")
numbered("Application must be hired (Status = 4, HiredAt set) → Lock wage message.")
numbered(
    "If already checked out → This student already completed check-out."
)
numbered(
    "If already checked in → treat as check-out path "
    "(unless check-out window closed → Approve missing check-out message)."
)
numbered(
    "If not checked in → check-in path; require current IST time within "
    "[StartsAt − 30 minutes, EndsAt + 60 minutes]."
)
numbered("Persist attendance timestamps with shop-local (IST) server time.")
numbered(
    "On check-out, compute worked minutes from CheckedInAt and CheckedOutAt on the server."
)

h3("Success responses")
bullet('Check-in: message “Student checked in successfully.” action = CheckIn, status Checked In')
bullet(
    'Check-out: message “Student checked out successfully.” action = CheckOut, '
    "status Checked Out, workedMinutes / workedHoursLabel set"
)

h3("Error responses (BadRequest)")
bullet("Invalid QR code.")
bullet("Lock the wage before checking this student in.")
bullet(
    "This QR code has expired. Check-in is only open from 30 minutes before the shift starts "
    "until 60 minutes after it ends."
)
bullet(
    "Check-out scan window has closed. Approve the missing check-out from the roster."
)
bullet("This student is already checked in. (race / duplicate check-in insert)")
bullet("This student already completed check-out.")

h2("3.4 POST /api/v1/employer/roster/{applicationId}/correct-checkout")
para(
    "Employer correction / approval workflow for missing check-outs after the scan window closes."
)
para("Request body (optional):")
bullet('{ "checkedOutAt": "2026-11-09T14:15:00" }')
para("If checkedOutAt is omitted:")
bullet("If now is at/after shift EndsAt → use EndsAt as approved check-out.")
bullet("Otherwise → use current IST shop time.")
para("Rules:")
bullet("Application must belong to this employer and be hired.")
bullet("Student must already be checked in.")
bullet("Duplicate check-out is rejected.")
bullet("Approved time must be after check-in.")
bullet("Working hours are calculated server-side from the two timestamps.")
para('Success message: “Missing check-out approved.”')

h1("4. Service & Persistence Details")

h2("4.1 Key files")
bullet("EmployerRosterService.cs – window rules, IST now, check-in/out branching, hours math")
bullet("IEmployerRosterService.cs / IEmployerRosterRepository.cs – contracts")
bullet("EmployerRosterRepository.cs – SQL context load + ShiftAttendance writes")
bullet("Domain entity: ShiftAttendance (CheckedInAt, CheckedOutAt, CheckedInByUserId, CheckedOutByUserId)")
bullet("ShiftCheckInCode – token hash lookup for scan")

h2("4.2 Time window (IST)")
para(
    "Shift StartsAt / EndsAt are stored as shop wall-clock times. "
    "Comparisons use ShopLocalNow() (India Standard Time / Asia/Kolkata), not raw UTC."
)
bullet("Check-in / check-out scan window: StartsAt − 30 min through EndsAt + 60 min")
bullet(
    "NeedsCheckoutCorrection: checked in, not checked out, and now > EndsAt + 60 min"
)

h2("4.3 Working hours")
para("Computed only on the server:")
bullet("workedMinutes = round((CheckedOutAt − CheckedInAt).TotalMinutes), minimum 0")
bullet("workedHoursLabel examples: “45 min”, “1 hr”, “2 hr 15 min”")
para("Frontend displays the API label; it does not own the final attendance duration.")

h2("4.4 Attendance status labels")
bullet("Not Arrived – no CheckedInAt")
bullet("Checked In – CheckedInAt set, CheckedOutAt null")
bullet("Checked Out – CheckedOutAt set")

h1("5. Sequence Summary")

h2("5.1 Check-in")
numbered("Scan QR → POST /roster/scan")
numbered("No attendance yet → RecordCheckInAsync")
numbered("UI shows Checked In + check-in clock time")

h2("5.2 Check-out")
numbered("Scan same QR again → POST /roster/scan")
numbered("Active attendance found (checked in, not out) → RecordCheckOutAsync")
numbered("Server returns hours → UI shows Checked Out + check-out time + hours")

h2("5.3 Missing check-out")
numbered("Second scan after EndsAt + 60 min → error directing employer to approve")
numbered("Employer clicks Approve check-out → POST /roster/{applicationId}/correct-checkout")
numbered("Server records check-out + hours → roster refreshes")

h1("6. Related UI Notes")
bullet(
    "QR generation / view / regenerate remain on Candidates and Roster View QR actions; "
    "those APIs are separate from scan (candidate QR endpoints)."
)
bullet(
    "Scan never trusts studentId/shiftId from the client – only the token, hashed and matched "
    "to ShiftCheckInCode for the signed-in employer."
)
bullet("Auth: Employer JWT required on all roster endpoints.")

h1("7. Quick Test Checklist")
numbered("Hire + lock wage; generate QR for the student.")
numbered("Set shift times so current IST is inside the window.")
numbered("Scan once → Checked In success banner; roster check-in time filled.")
numbered("Scan again → Checked Out success; hours appear on roster.")
numbered("Scan third time → already completed check-out error.")
numbered(
    "With Checked In only, move past EndsAt + 60 min (or wait) → Approve check-out appears; "
    "approve → Checked Out + hours."
)
numbered("Deny camera permission → scanner shows permission message; roster stays usable.")

out = Path(__file__).with_name("EarnMate_QR_Scanner_UI_and_APIs.docx")
doc.save(out)
print(out)
