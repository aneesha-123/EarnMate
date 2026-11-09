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


def para(text: str) -> None:
    doc.add_paragraph(text)


def bullet(text: str) -> None:
    doc.add_paragraph(text, style="List Bullet")


def numbered(text: str) -> None:
    doc.add_paragraph(text, style="List Number")


doc.add_heading("EarnMate – QR Code Generation & Check-In", 0)
subtitle = doc.add_paragraph(
    "Implementation Document (Backend, UI, SQL and Debug Test Cases)"
)
subtitle.runs[0].italic = True

meta = doc.add_paragraph()
meta.add_run("Project: ").bold = True
meta.add_run("EarnMate (Employer and Student Portal)\n")
meta.add_run("Feature: ").bold = True
meta.add_run(
    "Individual student QR generation, view, regenerate, and employer camera check-in\n"
)
meta.add_run("Stack: ").bold = True
meta.add_run(
    ".NET 8, SQL Server, React + TypeScript, TanStack Query, html5-qrcode / qrcode"
)

h1("1. Overview")
para(
    "EarnMate issues one secure QR code per hired student for a specific shift. "
    "The employer generates (or regenerates) the QR after the student is hired and "
    "the wage is locked in escrow. The student can view the same QR on My Applications. "
    "At the shop, the employer scans the student QR to record check-in."
)
para("Security design:")
bullet("QR image encodes only a random token (32 bytes, Base64).")
bullet("Student name, StudentId, ShiftId, and EmployerId are NOT encoded in the QR.")
bullet("Those IDs are stored on the ShiftCheckInCode database row.")
bullet(
    "Database stores TokenHash (SHA-256) and ProtectedToken (ASP.NET Data Protection ciphertext)."
)
bullet(
    "View QR decrypts ProtectedToken so the same image can be redrawn without storing "
    "the raw secret as the primary lookup value."
)

h1("2. How QR Generation Is Implemented")
h2("2.1 Business rules")
numbered("Student applies and receives an offer.")
numbered("Student accepts the offer.")
numbered(
    "Employer confirms hire (Confirm and Place in Escrow) -> Status = 4 (hired), HiredAt set, wage locked."
)
numbered("Employer clicks Generate QR / View QR (Candidates or Roster).")
numbered(
    "API creates one ShiftCheckInCode row bound to EmployerUserId + StudentUserId + ShiftId + ApplicationId."
)
numbered("If a code already exists, View QR returns the same token (no duplicate).")
numbered(
    "Regenerate QR replaces TokenHash and ProtectedToken; the old QR stops working."
)
numbered(
    "Student opens View QR Code on My Applications (hired only) to display the same code."
)

h2("2.2 Token creation (backend)")
bullet(
    "Plain token: RefreshTokenFactory.CreatePlainToken() -> RandomNumberGenerator 32 bytes -> Base64."
)
bullet("Hash: RefreshTokenFactory.Hash(token) -> SHA-256 hex (stored as TokenHash).")
bullet(
    "Protect: ICheckInTokenProtector / DataProtectionCheckInTokenProtector purpose EarnMate.ShiftCheckInCode.v1."
)
bullet(
    "Frontend draws the QR with the qrcode package (toDataURL) using only the returned token string."
)

h2("2.3 Check-in scan flow")
numbered("Employer opens Weekly Roster -> Scan Student QR.")
numbered("Browser requests camera permission; html5-qrcode reads the token.")
numbered("POST /api/v1/employer/roster/scan with { token }.")
numbered("API hashes the token and loads ShiftCheckInCode for this employer.")
numbered(
    "Validates: hired + HiredAt, token bound to student/shift, check-in window open, no active check-in."
)
numbered(
    "Check-in window: StartsAt minus 30 minutes through EndsAt plus 60 minutes."
)
numbered(
    "On success: insert/update ShiftAttendance.CheckedInAt and return "
    "\"Student checked in successfully.\""
)

h2("2.4 Main APIs")
bullet("GET /api/v1/employer/candidates/{id}/qr — lookup (does not create).")
bullet("POST /api/v1/employer/candidates/{id}/qr — generate once / return existing.")
bullet("POST /api/v1/employer/candidates/{id}/qr/regenerate — replace token.")
bullet("GET /api/v1/students/applications/{id}/qr — student view (hired only).")
bullet("GET /api/v1/employer/roster?weekStart= — weekly hired roster + attendance.")
bullet("POST /api/v1/employer/roster/scan — employer check-in from scanned token.")

h1("3. Backend Files Changed / Added")
h2("3.1 Domain and persistence")
bullet("Backend/EarnMate.Domain/Entities/Shift/ShiftCheckInCode.cs")
bullet("Backend/EarnMate.Domain/Entities/Shift/ShiftAttendance.cs")
bullet(
    "Backend/EarnMate.Infrastructure/Persistence/Configuration/ShiftCheckInCodeConfiguration.cs"
)
bullet(
    "Backend/EarnMate.Infrastructure/Persistence/Configuration/ShiftAttendanceConfiguration.cs"
)
bullet(
    "Backend/EarnMate.Infrastructure/Persistence/Configuration/CandidateQrContextRowConfiguration.cs"
)
bullet(
    "Backend/EarnMate.Infrastructure/Persistence/Configuration/CheckInScanContextRowConfiguration.cs"
)
bullet(
    "Backend/EarnMate.Infrastructure/Persistence/Configuration/EmployerRosterRowConfiguration.cs"
)
bullet(
    "Backend/EarnMate.Infrastructure/Persistence/EarnMateDbContext.cs — DbSets for ShiftCheckInCodes, ShiftAttendances"
)
bullet(
    "Backend/EarnMate.Infrastructure/Persistence/Migrations/20261106133000_AddShiftCheckInCode.cs"
)
bullet(
    "Backend/EarnMate.Infrastructure/Persistence/Migrations/20261107150000_AddShiftAttendance.cs"
)
bullet(
    "Backend/EarnMate.Infrastructure/Persistence/Migrations/EarnMateDbContextModelSnapshot.cs"
)

h2("3.2 Application layer")
bullet("Backend/EarnMate.Application/Models/DTO/CandidateQrResult.cs")
bullet("Backend/EarnMate.Application/Models/DTO/CandidateQrContextRow.cs")
bullet(
    "Backend/EarnMate.Application/Models/DTO/EmployerRosterModels.cs (roster + scan DTOs)"
)
bullet("Backend/EarnMate.Application/Candidates/ICheckInTokenProtector.cs")
bullet(
    "Backend/EarnMate.Application/Candidates/ICandidateListService.cs — GetQr / IssueQr / RegenerateQr"
)
bullet("Backend/EarnMate.Application/Candidates/CandidateListService.cs")
bullet("Backend/EarnMate.Application/Contracts/ICandidateListRepository.cs")
bullet(
    "Backend/EarnMate.Application/Students/IStudentApplicationService.cs — GetQrAsync"
)
bullet("Backend/EarnMate.Application/Students/StudentApplicationService.cs")
bullet("Backend/EarnMate.Application/Contracts/IStudentApplicationRepository.cs")
bullet("Backend/EarnMate.Application/Employers/IEmployerRosterService.cs")
bullet("Backend/EarnMate.Application/Employers/EmployerRosterService.cs")
bullet("Backend/EarnMate.Application/Contracts/IEmployerRosterRepository.cs")
bullet(
    "Backend/EarnMate.Application/Auth/RefreshTokenFactory.cs (reused for token + hash)"
)

h2("3.3 Infrastructure and API")
bullet("Backend/EarnMate.Infrastructure/Auth/DataProtectionCheckInTokenProtector.cs")
bullet(
    "Backend/EarnMate.Infrastructure/DependencyInjection.cs — DataProtection + QR/roster DI"
)
bullet("Backend/EarnMate.Infrastructure/Repositories/CandidateListRepository.cs")
bullet("Backend/EarnMate.Infrastructure/Repositories/StudentApplicationRepository.cs")
bullet("Backend/EarnMate.Infrastructure/Repositories/EmployerRosterRepository.cs")
bullet(
    "Backend/EarnMate.Api/Controllers/CandidateListController.cs — QR GET/POST/regenerate"
)
bullet(
    "Backend/EarnMate.Api/Controllers/StudentsController.cs — student application QR GET"
)
bullet(
    "Backend/EarnMate.Api/Controllers/EmployerRosterController.cs — weekly roster + scan"
)

h1("4. Frontend / UI Pages Changed")
h2("4.1 Employer Portal")
bullet(
    "Frontend/src/features/employer/pages/EmployerCandidatesPage.tsx — Generate QR / View QR after hire."
)
bullet(
    "Frontend/src/features/employer/pages/EmployerRosterPage.tsx — Weekly Roster, View QR, Regenerate QR, Scan Student QR, attendance status."
)
bullet(
    "Frontend/src/features/employer/components/StudentQrScanner.tsx — camera scanner modal (html5-qrcode)."
)
bullet("Frontend/src/App.tsx — /employer/roster route to EmployerRosterPage.")
bullet(
    "Frontend/src/services/candidateService.ts — getCandidateQr, generateCandidateQr, regenerateCandidateQr."
)
bullet("Frontend/src/services/rosterService.ts — getWeeklyRoster, scanStudentQr.")
bullet(
    "Frontend/src/api/routs.ts — employer.qr, regenerateQr, roster, rosterScan; students.applicationQr."
)

h2("4.2 Student Portal")
bullet(
    "Frontend/src/features/student/pages/StudentApplicationsPage.tsx — View QR Code on hired cards only."
)
bullet("Frontend/src/services/studentService.ts — getStudentApplicationQr.")

h2("4.3 Packages")
bullet("qrcode + @types/qrcode — draw QR image from token.")
bullet("html5-qrcode — employer camera scan.")

h1("5. SQL Changes")
h2("5.1 Table: ShiftCheckInCode")
para("Created by migration 20261106133000_AddShiftCheckInCode.")
bullet(
    "Columns: Id, EmployerUserId, StudentUserId, ShiftId, ApplicationId, TokenHash (nvarchar 64), ProtectedToken (nvarchar max), CreatedAt"
)
bullet(
    "Unique indexes: TokenHash; ApplicationId; (EmployerUserId, ShiftId, StudentUserId)"
)
bullet("FKs: Users (employer), Users (student), Shift")

h2("5.2 Table: ShiftAttendance")
para("Created by migration 20261107150000_AddShiftAttendance.")
bullet(
    "Columns: Id, EmployerUserId, StudentUserId, ShiftId, ApplicationId, CheckedInAt, CheckedOutAt, CheckedInByUserId, CheckedOutByUserId, CreatedAt"
)
bullet("Unique indexes: ApplicationId; (EmployerUserId, ShiftId, StudentUserId)")
bullet("Used for roster status: Not Arrived / Checked In / Checked Out")

h2("5.3 Related existing data")
bullet(
    "ShiftApplication.Status = 4 and HiredAt set by dbo.CandidateHire (hire + escrow lock)."
)
bullet(
    "Roster/scan queries use inline SQL joining ShiftApplication, Shift, StudentProfile, ShiftCheckInCode, ShiftAttendance."
)

h2("5.4 Helper SQL scripts for local testing")
bullet(
    "Backend/sql/TestQrCheckInWindow.sql — move a hired shift into the live check-in window; clear attendance."
)
bullet(
    "Backend/sql/TestQrShift2007.sql — update Shift Id 2007 times for window testing."
)

h1("6. Attendance Status Mapping")
bullet("Not Arrived — no CheckedInAt")
bullet("Checked In — CheckedInAt set, CheckedOutAt null")
bullet("Checked Out — CheckedOutAt set")

h1("7. Debug Test Cases")
para(
    "Use these cases while debugging in Visual Studio (API) and Chrome DevTools (UI). "
    "Keep the Network tab open for /qr and /roster/scan."
)

h2("7.1 Preconditions")
numbered(
    "API running: https://localhost:7207 (doppler run -- dotnet run --launch-profile https)."
)
numbered("Frontend: http://127.0.0.1:5173")
numbered("Employer account signed in (role Employer).")
numbered("Student account available for accept-offer / View QR.")
numbered(
    "Breakpoint suggestions: CandidateListService.IssueQrAsync, RegenerateQrAsync, EmployerRosterService.CheckInFromQrAsync."
)

h2("7.2 TC-QR-01 — Generate QR only after hire")
bullet(
    "Steps: Open Candidates -> hire only after student accepted -> Generate QR appears under Confirm and Place in Escrow."
)
bullet(
    "Expected: POST /candidates/{id}/qr returns 200, token present. ShiftCheckInCode row inserted."
)
bullet(
    "Debug: Break in IssueQrAsync; confirm Status == 4 and HiredAt not null before CreatePlainToken."
)

h2("7.3 TC-QR-02 — No duplicate QR")
bullet("Steps: After first generate, click View QR again (or POST qr again).")
bullet(
    "Expected: Same token returned, created=false. No second ShiftCheckInCode row for ApplicationId."
)
bullet(
    "Debug: Watch GetCheckInProtectedTokenAsync returning existing ProtectedToken."
)

h2("7.4 TC-QR-03 — QR payload has no PII")
bullet(
    "Steps: Generate QR -> inspect API token -> decode QR image content (only token string)."
)
bullet(
    "Expected: Random token only; no student name, email, or ids inside the QR. Name/title are UI labels only."
)

h2("7.5 TC-QR-04 — Student View QR")
bullet(
    "Steps: Sign in as hired student -> My Applications -> Hired -> View QR Code."
)
bullet(
    "Expected: GET /students/applications/{id}/qr returns generated true after employer generated it. If not generated yet: generated false + friendly message."
)
bullet("Debug: StudentsController.ApplicationQr; StudentApplicationService.GetQrAsync.")

h2("7.6 TC-QR-05 — Regenerate QR invalidates old token")
bullet(
    "Steps: View QR (note token A) -> Regenerate QR -> new image -> scan with token A."
)
bullet(
    "Expected: New token B stored. Old token A returns Invalid QR code. TokenHash updated."
)
bullet("Debug: RegenerateQrAsync -> ReplaceCheckInCodeAsync.")

h2("7.7 TC-QR-06 — Check-in success inside window")
bullet(
    "Steps: Ensure shift StartsAt/EndsAt around now (use TestQrCheckInWindow.sql if needed). Clear ShiftAttendance. Scan student QR."
)
bullet(
    "Expected: 200 Student checked in successfully. Roster shows Checked In and CheckedInAt filled."
)
bullet("Debug: CheckInFromQrAsync window checks; RecordCheckInAsync insert.")

h2("7.8 TC-QR-07 — Expired outside window")
bullet(
    "Steps: Use an old shift still hired -> Scan QR (even after regenerate)."
)
bullet(
    "Expected: 400 expired message. Window is StartsAt-30m to EndsAt+60m. Regenerating does NOT extend the window."
)
bullet("Debug: now outside window -> CheckInScanStatus.Expired.")

h2("7.9 TC-QR-08 — Duplicate active check-in")
bullet("Steps: Successful check-in once -> scan same QR again.")
bullet("Expected: 400 This student is already checked in.")
bullet("Debug: CheckedInAt not null and CheckedOutAt null -> Duplicate.")

h2("7.10 TC-QR-09 — Invalid token")
bullet("Steps: POST /roster/scan with a random string.")
bullet("Expected: 400 Invalid QR code.")
bullet("Debug: GetScanContextByTokenHashAsync returns null.")

h2("7.11 TC-QR-10 — Camera permission")
bullet(
    "Steps: Roster -> Scan Student QR -> deny camera -> allow camera."
)
bullet(
    "Expected: Clear permission message when denied; scanner starts when allowed. Roster page must not go blank."
)

h2("7.12 TC-QR-11 — Wrong employer")
bullet(
    "Steps: Generate QR as Employer A. Call scan API as Employer B."
)
bullet(
    "Expected: Invalid QR code (token hash lookup scoped to EmployerUserId)."
)

h2("7.13 Suggested debugger watch list")
bullet("employerUserId from JWT NameIdentifier")
bullet("context.Status, context.HiredAt, context.StartsAt, context.EndsAt")
bullet("tokenHash = RefreshTokenFactory.Hash(token)")
bullet("CheckedInAt / CheckedOutAt")
bullet("CandidateQrResult.Token (local debug only; do not log in production)")

h1("8. Quick Manual Verification Checklist")
bullet("[ ] Hire succeeds -> Generate QR visible")
bullet("[ ] View QR shows name + shift title under image")
bullet("[ ] Student hired card shows View QR Code")
bullet("[ ] Roster lists hired student with Not Arrived")
bullet("[ ] Scan inside window -> Checked In")
bullet("[ ] Second scan -> already checked in")
bullet("[ ] Outside window -> expired message")
bullet("[ ] Regenerate -> old QR invalid, new QR visible")

h1("9. Notes")
bullet(
    "Expired refers to the shift check-in time window, not the act of regenerating the QR."
)
bullet("Controllers do not inject repositories/mappers; services own orchestration.")
bullet("Do not commit secrets (.env / Doppler) into documentation or the repository.")

footer = doc.add_paragraph(
    "End of document — EarnMate QR Code Generation and Check-In"
)
footer.runs[0].italic = True

out = Path(
    r"D:\brocamp\Modules\Project1\EarnMate\Docs\EarnMate_QR_Code_Generation_Implementation.docx"
)
out.parent.mkdir(parents=True, exist_ok=True)
doc.save(out)
print(out)
