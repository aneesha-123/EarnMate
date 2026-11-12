# EarnMate Notifications — Beginner Guide

**Who this is for:** You are new to notifications / SignalR / realtime apps.  
**What this explains:** What we built in EarnMate, **in the order we built it**, and **why each step exists**.  
**Companion doc:** For deep architecture and interview Q&A, see `NOTIFICATION_ARCHITECTURE.md`.

---

## The big idea (in plain English)

Imagine WhatsApp, but only for EarnMate events:

1. Something important happens (a student applies, an employer sends an offer, a shift changes).
2. EarnMate **saves a message** in the database for the right person.
3. If that person is online, EarnMate **pushes** the message to their browser instantly (bell badge updates).
4. If they are offline, the message is still in the database — they see it next time they open the app.

So notifications are **two channels working together**:

| Channel | What it is | Why we need it |
|---|---|---|
| **Database + REST API** | Permanent inbox | History, unread count, works offline |
| **SignalR (realtime)** | Live “ping” to open browsers | Instant bell update without refreshing |

**Rule we follow:** *Save first, then try to push live.*  
If the live push fails, the user still has the notification in their inbox.

---

## Words you will see a lot

| Word | Simple meaning |
|---|---|
| **Notification** | One inbox row: title, message, type, read/unread, optional link to a shift/application |
| **REST API** | Normal HTTP calls (`GET` / `PATCH`) the React app uses to load and mark notifications |
| **SignalR** | Microsoft library that keeps a live connection (usually WebSocket) from browser ↔ server |
| **Hub** | The SignalR “door” on the server: `/hubs/notifications` |
| **JWT** | Login token that proves “I am user 42” |
| **TanStack Query** | React cache for API data (list + unread count) so the UI updates smoothly |
| **Outbox** | A more advanced “don’t lose events” pattern — **we did not build this yet** |

---

## Picture of the whole system

```text
  Student / Employer browser
  ┌─────────────────────────────────────┐
  │  🔔 Bell + dropdown                 │
  │  TanStack Query (list + unread)     │
  │  SignalR connection (live updates)  │
  └──────────────┬──────────────────────┘
                 │
        REST (history)     SignalR (live)
                 │                 │
                 ▼                 ▼
         NotificationController   NotificationHub
                 │                 ▲
                 ▼                 │
         NotificationService      │
                 │                 │
                 ▼                 │
         Save to SQL Server  ──►  then push to that user only
```

---

# What we implemented — step by step

We built this in **layers**, like floors of a building.  
Lower floors (database) first. UI last. That way each step could be tested alone.

---

## Step 1 — Save notifications in the database

### What we built
- Entity: `EarnMate.Domain/Entities/Notification/Notification.cs`
- Table: `dbo.Notification`
- EF configuration + migration: `20261111092419_AddNotification`

### What a row looks like

| Field | Why it exists |
|---|---|
| `UserId` | Whose inbox this belongs to |
| `Title` / `Message` | What the user reads |
| `Type` | Machine-friendly name (`ApplicationOffer`, `ShiftUpdated`, …) so the UI can navigate |
| `ReferenceId` / `ReferenceType` | Optional “open this shift / application” |
| `IsRead` / `ReadAt` | Badge and “mark as read” |
| `CreatedAt` | Newest-first sorting |

### Why this step first?
Without a database row, a live toast disappears forever when you refresh.  
The inbox is the **source of truth**.

---

## Step 2 — Repository + NotificationService (business rules)

### What we built
- `NotificationRepository` — talks to SQL with EF Core  
- `NotificationService` — create, list (paged), unread count, mark one read, mark all read  

### Important rule
Every read/update is filtered by **the logged-in user’s id**.  
User A cannot mark User B’s notification as read.

### Why?
Controllers should stay thin.  
All “how notifications work” logic lives in one service, easy to reuse from workflows and from the API.

---

## Step 3 — REST API (so the React app can load the inbox)

### What we built
Controller: `EarnMate.Api/Controllers/NotificationController.cs`  
Base URL: `/api/v1/notifications` (JWT required)

| Endpoint | What the UI uses it for |
|---|---|
| `GET /` | Load inbox pages |
| `GET /unread-count` | Number on the bell |
| `PATCH /{id}/read` | Click one notification |
| `PATCH /read-all` | “Mark all as read” |
| `POST /test-push` | Dev helper: create + push to **yourself** only |

### Why?
SignalR is great for “something just happened.”  
REST is required for:

- first page load  
- users who were offline  
- marking read  
- after reconnect (catch up)

---

## Step 4 — SignalR Hub (the live door)

### What we built
- Hub class: `NotificationHub` at `/hubs/notifications`
- Registered in `Program.cs` with `AddSignalR()` + `MapHub`
- JWT special case: browsers cannot easily put `Authorization` on WebSockets, so the token is sent as `access_token` **only on the hub URL**

### Why a Hub?
The server needs a permanent-ish connection to each open browser so it can say:  
“Hey user 42, you have a new notification” **without waiting for a refresh**.

### Security basics
- You must be logged in to connect  
- If the JWT has no user id, the connection is aborted  
- Clients **cannot** tell the hub “send this to another user” — only server code can push

---

## Step 5 — Delivery service (save + push together)

### What we built
`NotificationDeliveryService.DeliverToUserAsync`:

1. **Create** the notification in SQL  
2. **Then** call `NotificationRealtimePublisher` → `Clients.User(userId)` → event name `ReceiveNotification`  
3. If push fails → **log a warning**, but keep the saved row  

Helper used by workflows: `TryDeliverAsync` — never crashes the main business action if notify fails.

### Why this shape?
Hiring someone must succeed even if SignalR hiccups.  
Losing a toast is annoying. Losing a hire because of a toast would be bad.

```text
Business action succeeds
        ↓
TryDeliverAsync
        ↓
   Save to DB  ──success──►  Try SignalR push
                                ↓ fail?
                            User still has inbox row
```

---

## Step 6 — Wire real EarnMate workflows

After existing business actions succeed, we call `TryDeliverAsync`.

| When this happens | Who is notified | Type |
|---|---|---|
| Student applies to a shift | Employer | `ApplicationSubmitted` |
| Employer sends / updates offer | Student | `ApplicationOffer` |
| Employer rejects | Student | `ApplicationRejected` |
| Employer hires | Student | `ApplicationHired` |
| Student accepts offer | Employer | `OfferAccepted` |
| Shift details updated | Assignees | `ShiftUpdated` |
| Attendance check-in | Relevant other party (not the person who scanned) | `AttendanceCheckIn` |

Code lives in services like:

- `StudentApplicationService`
- `CandidateListService`
- `ShiftService`
- `EmployerRosterService`

### Why only these?
We only hooked **features that already exist**.  
We did **not** invent cancel/payment notifications for APIs that are not in the product yet.

---

## Step 7 — React SignalR connection

### What we built
`Frontend/src/services/notificationConnection.ts`

- One shared connection per browser tab session  
- Starts when the user is logged in  
- Stops on logout  
- Uses `withAutomaticReconnect()` so temporary network blips can recover  
- Listens for server event: `ReceiveNotification`

Host component: `NotificationConnectionHost` (mounted in the authenticated app).

### Why a singleton helper?
React Strict Mode and multiple components can mount/unmount often.  
A careful start/stop + consumer count avoids “connect, disconnect, connect” loops and leaked listeners.

---

## Step 8 — Bell UI

### What we built
Under `Frontend/src/features/notifications/components/`:

- `NotificationBell` — icon + unread badge  
- `NotificationDropdown` / `NotificationList` / `NotificationItem` — inbox UI  
- Navigation helper maps `Type` + references to the right page  

### Why?
Realtime data is useless if the user cannot see it.  
The bell is the everyday surface; SignalR just keeps it fresh.

---

## Step 9 — TanStack Query (smart cache)

### What we built
- Query keys like `['notifications']`, unread count, and paginated lists  
- When a live `ReceiveNotification` arrives → merge into cache (`applyRealtimeNotification`)  
- Deduplicate by notification `id` (same push twice won’t double the badge)  
- On reconnect → invalidate queries so REST refetches anything missed  
- On logout → clear notification queries  

### Why?
Without a cache bridge:

- You would refetch the whole list on every push, or  
- The bell would not update until manual refresh  

TanStack Query keeps REST history and live events in one place the UI already trusts.

---

## Step 10 — Auth, CORS, and “only my notifications”

### What we configured
- JWT on REST and Hub  
- CORS allows the Vite app (`localhost:5173` / `5174`) **with credentials** (needed for SignalR)  
- All inbox queries scoped by `UserId` from the token  

### Why student vs employer isolation works
We do **not** broadcast “all students” or “all employers.”  
We send to **one user id**.  
If the wrong person never gets an event, it is usually a **wrong recipient id in the workflow**, not a SignalR “role channel.”

---

# A full story: apply → employer sees it live

1. Student clicks Apply.  
2. `StudentApplicationService` saves the application successfully.  
3. It calls `TryDeliverAsync` for the **employer** user id with type `ApplicationSubmitted`.  
4. Row inserted into `Notification` for that employer.  
5. If the employer has the site open, SignalR pushes `ReceiveNotification`.  
6. Employer’s React cache updates → badge `+1` → new row at top of dropdown.  
7. If the employer was offline, nothing live happens — but when they open EarnMate, `GET /notifications` still shows it.

---

# What we intentionally did **not** build (yet)

| Topic | Status | Beginner explanation |
|---|---|---|
| **Transactional Outbox** | Not implemented | Extra table + background worker so “business save” and “notify” cannot get out of sync. Proposed, not coded. |
| RabbitMQ / Kafka | Not used | Heavy message buses; not needed for a single-app inbox yet |
| Email / SMS | Not part of this feature | This is **in-app** notifications only |
| Azure SignalR | Not required for local/single server | Needed later if you run **many API servers** |

---

# How to try it yourself (simple checklist)

1. Run API on `http://localhost:5011`.  
2. Run Frontend (Vite) with `VITE_API_BASE_URL=http://localhost:5011`.  
3. Log in as a student or employer.  
4. Open browser DevTools → Network → look for SignalR negotiate to `/hubs/notifications`.  
5. Call `POST /api/v1/notifications/test-push` (while logged in) — you should get a row + live event for **yourself**.  
6. Or trigger a real workflow (apply / offer / etc.) and watch the **other** user’s bell.

---

# Commands to run — and **why** each one exists

Use **PowerShell**. Start the API first. Replace emails/passwords with your seed users if different.

These commands are not “extra features.” Each one proves **one idea** in the notification design.

### 0) Start API + Frontend

```powershell
# WHY: Without the API, nothing can save or push notifications.
cd D:\brocamp\Modules\Project1\EarnMate\Backend
dotnet run --project EarnMate.Api\EarnMate.Api.csproj --launch-profile http
```

```powershell
# WHY: The bell UI + SignalR client live in the React app.
cd D:\brocamp\Modules\Project1\EarnMate\Frontend
$env:VITE_API_BASE_URL = "http://localhost:5011"
npm run dev -- --host 127.0.0.1 --port 5173
```

---

### 1) Login — get a JWT

```powershell
# WHY: Every notification API and the SignalR hub need to know WHO you are (JWT "sub" = user id).
$login = Invoke-RestMethod -Method Post `
  -Uri "http://localhost:5011/api/v1/auth/login" `
  -ContentType "application/json" `
  -Body (@{ email = "student01@earnmate.test"; password = "Password@123" } | ConvertTo-Json)

$token = $login.data.token
$userId = $login.data.userId
$headers = @{ Authorization = "Bearer $token" }

Write-Host "userId=$userId"
Write-Host "token length=$($token.Length)"
```

**What you learn:** No token → 401. Wrong user in token → you see the wrong inbox.

---

### 2) Create a notification (`test-push`)

```powershell
# WHY: Proves "persist + push" for YOUR account only (no body recipient — safer).
$created = Invoke-RestMethod -Method Post `
  -Uri "http://localhost:5011/api/v1/notifications/test-push" `
  -Headers $headers

$created | ConvertTo-Json -Depth 5
$id = $created.data.id
Write-Host "created id=$id isRead=$($created.data.isRead)"
```

**What you learn:** A row is saved even if the browser is closed (push may have nobody listening).

---

### 3) Peek in SQL (optional but powerful)

```powershell
# WHY: Database is the source of truth. SignalR is only a live tap on the shoulder.
sqlcmd -S localhost -d EarnMate -E -C -Q `
  "SELECT TOP 5 Id, UserId, Title, Type, IsRead, CreatedAt FROM dbo.Notification WHERE UserId = $userId ORDER BY Id DESC"
```

**What you learn:** If SQL has the row but the bell is empty → frontend/cache/connection issue, not create logic.

---

### 4) List my inbox (GET)

```powershell
# WHY: REST is how the app loads history on first open / after reconnect / when offline misses happen.
$list = Invoke-RestMethod -Method Get `
  -Uri "http://localhost:5011/api/v1/notifications?pageNumber=1&pageSize=20" `
  -Headers $headers

$list.data.totalCount
$list.data.items | Select-Object id, title, type, isRead | Format-Table
```

**What you learn:** Inbox works without SignalR. Realtime is optional sugar on top of REST.

---

### 5) Unread count (bell badge)

```powershell
# WHY: The red/brand number on the bell comes from this endpoint (and live cache updates).
$unread = Invoke-RestMethod -Method Get `
  -Uri "http://localhost:5011/api/v1/notifications/unread-count" `
  -Headers $headers

$unread.data.unreadCount
```

**What you learn:** Badge is not magic — it is a counted query of `IsRead = 0` for your user.

---

### 6) Mark one as read

```powershell
# WHY: Clicking a notification must update ONLY your row (ownership).
Invoke-RestMethod -Method Patch `
  -Uri "http://localhost:5011/api/v1/notifications/$id/read" `
  -Headers $headers | ConvertTo-Json -Depth 5

# Re-check unread — should drop by 1
(Invoke-RestMethod -Method Get -Uri "http://localhost:5011/api/v1/notifications/unread-count" -Headers $headers).data.unreadCount
```

**What you learn:** Read state lives in SQL (`IsRead` / `ReadAt`), then UI cache mirrors it.

---

### 7) Ownership check (another user must fail)

```powershell
# WHY: Security — User B must not mark User A's notification.
$loginB = Invoke-RestMethod -Method Post `
  -Uri "http://localhost:5011/api/v1/auth/login" `
  -ContentType "application/json" `
  -Body (@{ email = "employer@earnmate.test"; password = "Password@123" } | ConvertTo-Json)

$headersB = @{ Authorization = "Bearer $($loginB.data.token)" }

try {
  Invoke-WebRequest -Method Patch `
    -Uri "http://localhost:5011/api/v1/notifications/$id/read" `
    -Headers $headersB -UseBasicParsing
  Write-Host "UNEXPECTED: other user succeeded"
} catch {
  Write-Host "Expected failure status:" ([int]$_.Exception.Response.StatusCode)
}
```

**What you learn:** Expect **404**. Server filters by `UserId` from JWT, not “any id you type.”

---

### 8) Mark all as read

```powershell
# WHY: One click clears the badge for the whole inbox.
Invoke-RestMethod -Method Patch `
  -Uri "http://localhost:5011/api/v1/notifications/read-all" `
  -Headers $headers | ConvertTo-Json -Depth 5

(Invoke-RestMethod -Method Get -Uri "http://localhost:5011/api/v1/notifications/unread-count" -Headers $headers).data.unreadCount
# WHY expect 0: all of YOUR unread rows were updated.
```

---

### 9) See SignalR live (UI + one command)

Keep frontend logged in as the same user (bell visible). Then run `test-push` again from step 2 **without refreshing the page**.

```powershell
# WHY: If the hub is connected, Clients.User(yourId) pushes ReceiveNotification and the badge jumps.
Invoke-RestMethod -Method Post `
  -Uri "http://localhost:5011/api/v1/notifications/test-push" `
  -Headers $headers | ConvertTo-Json -Depth 5
```

**What you learn:**

- Badge/list updates **without F5** → SignalR + TanStack cache path works.  
- SQL row exists but UI needs refresh → connection/cache path broken; REST still fine.

In the browser DevTools → Network, filter `hubs/notifications` — that negotiate/WebSocket exists **because** browsers cannot rely on refresh for live inbox.

---

### 10) Offline catch-up (why REST still matters)

1. Browser DevTools → Network → **Offline**.  
2. Run `test-push` from PowerShell (API still online).  
3. Set browser **Online** again; wait for reconnect / open the bell.

```powershell
# WHY: Push is missed while offline, but the row was saved — GET/reconnect restore truth.
Invoke-RestMethod -Method Post -Uri "http://localhost:5011/api/v1/notifications/test-push" -Headers $headers | Out-Null
Invoke-RestMethod -Method Get -Uri "http://localhost:5011/api/v1/notifications/unread-count" -Headers $headers
```

**What you learn:** EarnMate is **persist-first**. SignalR is best-effort; SQL + GET are the safety net.

---

### Mini map: command → design idea

| Command | Design idea it proves |
|---|---|
| Login | JWT identity (`sub`) |
| `test-push` | Persist-then-push (self only) |
| SQL `SELECT` | DB is source of truth |
| `GET /notifications` | History / offline catch-up |
| `GET /unread-count` | Bell badge |
| `PATCH .../read` | Per-item read state |
| Other user’s `PATCH` → 404 | Ownership security |
| `PATCH .../read-all` | Clear whole badge |
| `test-push` while UI open | SignalR live delivery |
| Offline then online | Why we keep REST + invalidate on reconnect |

Malayalam step-by-step UI testing: `NOTIFICATION_TESTING_GUIDE_ML.md`.

---

# Where to look in the code (cheat sheet)

**Backend**

| Piece | Folder / file |
|---|---|
| Table entity | `EarnMate.Domain/Entities/Notification/` |
| Service | `EarnMate.Application/Notifications/NotificationService.cs` |
| Save + push | `NotificationDeliveryService.cs` |
| Types | `NotificationTypes.cs` |
| REST | `EarnMate.Api/Controllers/NotificationController.cs` |
| Hub | `EarnMate.Api/Hubs/NotificationHub.cs` |
| Live publisher | `EarnMate.Api/Notifications/NotificationRealtimePublisher.cs` |

**Frontend**

| Piece | Folder / file |
|---|---|
| SignalR lifecycle | `src/services/notificationConnection.ts` |
| REST client | `src/services/notificationService.ts` |
| Cache merge | `src/features/notifications/notificationCache.ts` |
| Bell UI | `src/features/notifications/components/` |
| Auto connect | `NotificationConnectionHost.tsx` |

---

# Mental model to remember

> **Database = memory**  
> **REST = reading the memory**  
> **SignalR = a tap on the shoulder when something new was written**  
> **TanStack Query = the React brain that keeps UI in sync with both**

If you only remember one design choice from EarnMate:

> **Persist first, push second — never let a failed toast undo real work.**

---

*When you outgrow this guide, read `NOTIFICATION_ARCHITECTURE.md` for diagrams, security, scaling, testing results, and interview questions.*
