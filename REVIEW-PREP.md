# EarnMate – Review Prep (Questions & Answers)

Use this as a speaking script. Prefer short answers first, then one example.

---

## 1. Project overview

### Q: What is EarnMate?
**A:** EarnMate is a Kathmandu Valley student micro-shift portal. Students find short campus-friendly shifts; local employers (shops) post shifts, review applicants, send offers, and confirm hire with escrow-related UX. Stack: **.NET 8 API + SQL Server + React (TypeScript)**.

### Q: What module / features did you implement?
**A:** Mainly **Module 1 Auth** plus related student/employer flows:
- Register / Login / Refresh / Logout  
- Forgot password (OTP → verify → reset)  
- Student: job list, apply, my applications, accept offer  
- Employer: post shift (draft/publish), candidates (shortlist / offer / hire / decline)

### Q: Why this problem?
**A:** Students need clash-free short shifts near campus; employers need verified student labor for peak hours, with clear application → offer → hire flow.

---

## 2. Architecture

### Q: Explain your solution structure.
**A:** Clean-ish layered .NET:
| Layer | Project | Responsibility |
|--------|---------|----------------|
| API | `EarnMate.Api` | Controllers, JWT auth, Swagger, Serilog, CORS |
| Application | `EarnMate.Application` | Services, DTOs, FluentValidation, interfaces |
| Domain | `EarnMate.Domain` | Entities |
| Infrastructure | `EarnMate.Infrastructure` | EF Core, repositories, JWT helper, DI |
| Frontend | `Frontend` | React + TanStack Query + Axios |

### Q: How do you follow SOLID?
**A:** Examples:
- **S:** Controllers only validate + call services; no DB logic in controllers  
- **O / D:** `IPasswordResetNotifier` — today logging, later SMTP without changing `AuthService`  
- **I:** Separate repos (`IPasswordResetRepository`, `IRefreshTokenRepository`, etc.)  
- Controllers do **not** inject `IRepository` / `IMapper` directly (service layer owns that)

### Q: Why FluentValidation and AutoMapper?
**A:** FluentValidation keeps request rules out of controllers. AutoMapper maps register/login results to response DTOs (`AuthResponseData`). Version used: **AutoMapper 13.0.1**.

### Q: Why Serilog?
**A:** Structured logs to console + rolling file. Used for auth events and (locally) password-reset codes. We do **not** log passwords, hashes, refresh tokens, or JWT keys.

---

## 3. Authentication & JWT

### Q: How does login work?
**A:**
1. Client `POST /api/v1/auth/login` with email/phone + password  
2. `AuthService` finds user, loads role  
3. Issues **JWT** (access) + **refresh token**  
4. Revokes previous active refresh tokens for that user  
5. Returns tokens in `AuthResponseData`

### Q: What is inside the JWT?
**A:** Created by `JwtTokenGenerator.Create` — HMAC-SHA256, claims include **sub** (user id) and **role**, expiry ~**15 minutes**. Validated with Issuer / Audience / signing key from config.

### Q: Register returns JWT or not?
**A:** **Register does not return JWT.** User must login after register. Login and refresh return tokens.

### Q: How does refresh work?
**A:**
1. Client sends refresh token to `POST /api/v1/auth/refresh`  
2. Hash the token → `GetActiveByHashAsync`  
3. If valid: revoke/rotate as designed, issue new access + refresh  
4. Response again includes both `token` and `refreshToken`

### Q: What does `RevokeActiveForUserAsync` do?
**A:** Marks all active refresh tokens for that user as revoked. Called on **login** (and after **password reset**) so old sessions cannot keep refreshing.

### Q: What does `GetActiveByHashAsync` do?
**A:** Looks up a refresh token by **hash** (plain token never stored). Used on refresh/logout to find the current valid row.

### Q: Frontend: where is `/login` vs API login?
**A:** Three different “login” concepts:
- Browser route `/login` → `App.tsx` → `LoginPage`  
- Function `login()` in `authService.ts`  
- API path `apiRoutes.auth.login` = `/api/v1/auth/login`

### Q: How is the frontend protected?
**A:** `RequireAuth` checks `earnmate_token` in `localStorage`; if missing, redirect to `/login`. Employer layout also gates by role. TanStack Query does not retry on **401/403**.

---

## 4. Forgot password (high chance in review)

### Q: Explain forgot-password flow end to end.
**A:**
1. **Forgot:** `POST /api/v1/auth/forgot-password` `{ contact }`  
2. If active user: invalidate old resets → create 6-digit OTP → store **CodeHash** → notify  
3. **Verify:** `POST /api/v1/auth/verify-reset-code` → on success return **resetToken**, store **ResetTokenHash**  
4. **Reset:** `POST /api/v1/auth/reset-password` → update `PasswordHash`, mark reset used, **revoke refresh tokens**  
5. UI: `/forgot-password` steps contact → OTP → new password → done → login

### Q: Why didn’t I get an email?
**A:** By design for local/dev. `LoggingPasswordResetNotifier` logs the OTP in the **API console**, not SMTP. Interface allows swapping to real email later.

### Q: Where is the OTP stored?
**A:** Table `PasswordReset`, column **`CodeHash`** only (SHA-256). Plain OTP is never stored. After verify, **`ResetTokenHash`** stores the reset-token hash (`NULL` until verified).

### Q: Why both CodeHash and ResetTokenHash?
**A:**
- `CodeHash` = proves ownership via OTP  
- `ResetTokenHash` = short-lived permission to set new password after OTP succeeds  
Not the same as login JWT/refresh tokens.

### Q: Why is reset token not the same as login refresh token?
**A:** Login tokens mean “you are signed in.” Reset token means “you may change password once.” After reset, user must login again to get JWT + refresh.

### Q: Why `_passwordResetNotifier`?
**A:** Separates **auth logic** from **delivery**. AuthService creates/stores OTP; notifier delivers it (log today, email/SMS later). DIP + testability.

### Q: Security choices you can mention
**A:**
- Always return success on forgot (no user enumeration)  
- OTP hashed; attempt limit (5) then invalidate  
- OTP ~10 min; reset token ~15 min after verify  
- On reset: revoke active refresh sessions  
- Never log passwords / plain refresh / JWT key

### Q: SQL for this feature?
**A:** Combined scripts in `Backend/sql/EarnMate-All-Scripts.sql` (PasswordReset + AcceptedAt + OfferAccept + StudentApplicationList).

---

## 5. Roles, candidates, applications

### Q: Student vs employer routes?
**A:** JWT role claim. Student APIs under `/api/v1/students/...` and shift list/apply. Employer candidates under `/api/v1/employer/candidates`. Using a student token on employer routes → **403** (and UI should not retry forever).

### Q: Why `CandidateListController` not `EmployersController`?
**A:** `EmployersController` is for employer **profile** (`/me`). Candidate list/actions are a separate resource under `api/v1/employer/candidates`.

### Q: Application statuses?
**A:** `ShiftApplication.Status`:
| Value | Meaning |
|------|---------|
| 1 | review |
| 2 | shortlisted |
| 3 | interview |
| 4 | hired |
| 5 | declined |
| 6 | offered |

Student **accept** sets `AcceptedAt` while status can stay **offered (6)** until employer **hire** sets status **4** and `HiredAt`.

### Q: Offer vs hire?
**A:** Offer = employer sends offer (status 6). Accept = student confirms (`AcceptedAt`). Hire / Confirm Escrow = employer finalizes hire (status 4). Hire path does not debit a vault table in current implementation.

### Q: How does student apply / HasApplied work?
**A:** Apply via SP-backed write. Job list returns `HasApplied` so Quick Apply can disable if already applied.

---

## 6. EF Core vs stored procedures

### Q: When EF vs stored procedures?
**A:**
- **EF Code First** for auth entities (`User`, `RefreshToken`, `PasswordReset`), profiles, shift draft CRUD where modeled  
- **Stored procedures** via keyless `FromSqlInterpolated` / `EXEC` for many **reads** and for **ShiftApplication** writes (no EF entity for ShiftApplication writes) — e.g. shift list, candidate list, student applications, offer accept, apply

### Q: Why SPs for applications?
**A:** Mentor/module rule: new application-related reads/writes go through SPs for control, filtering, paging, and consistent status rules in SQL.

---

## 7. Frontend

### Q: Frontend stack?
**A:** React + TypeScript, React Router, Axios (`apiClient`), TanStack Query for server state, Tailwind for UI.

### Q: How does forgot-password UI talk to API?
**A:** `ForgotPasswordPage` uses mutations calling `forgotPassword` / `verifyResetCode` / `resetPassword` in `authService.ts`, routes from `api/routs.ts`.

---

## 8. Honest “trap” questions (be ready)

### Q: Is password verified on login?
**A:** Hashing uses `PasswordHasher<User>`. **Verify on login is currently commented out** in `AuthService` — call this out as known/temporary if asked; reset still updates `PasswordHash` correctly for when verify is re-enabled.

### Q: Is email production-ready?
**A:** No — logging notifier only. Production needs SMTP/SMS and secrets in config, not console.

### Q: Any known package warning?
**A:** AutoMapper 13.0.1 may show a NuGet vulnerability advisory; team pinned that version by requirement.

### Q: Controllers injecting repositories?
**A:** Should not — services only. If asked to show code, open `AuthController` → `IAuthService`.

---

## 9. Demo script (5–7 minutes)

1. **Register or login** as student → show JWT in network / storage  
2. **Jobs** → apply → Quick Apply disabled when `HasApplied`  
3. **My Applications** → show statuses  
4. Login as **employer** → candidates → shortlist → offer  
5. Student **accept** offer  
6. Employer **hire**  
7. **Forgot password:** request → copy OTP from API log → verify → reset → login again  

API base: `https://localhost:7207`  
Frontend: `http://localhost:5173`

---

## 10. One-liners to memorize

- **JWT** = short access; **refresh** = get new access without password  
- **OTP hash** in `PasswordReset.CodeHash`; **reset token hash** after verify  
- **Notifier** = how we send OTP; auth service = how we create OTP  
- **Register ≠ login tokens**; register has no JWT  
- **Controller → Service → Repository/SP**; no repo in controller  
- **403 on candidates** usually wrong role token, not empty data  

---

*Generated for EarnMate Module-1 / auth-focused review. Update answers if login password verify or SMTP is enabled later.*
