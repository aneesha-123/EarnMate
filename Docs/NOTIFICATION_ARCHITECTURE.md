# EarnMate Notification System — Architecture & Verification

**Audience:** Senior engineers / interview prep  
**Stack:** .NET 8 (Clean Architecture) · SQL Server · SignalR · React · TanStack Query · JWT  
**Status date:** 2026-11-11  
**Transactional Outbox:** **Not implemented** (proposed; persist-then-push is the current pattern)

---

## 1. Business requirements

| Requirement | Behavior |
|---|---|
| In-app inbox | Each authenticated user has a private notification list (newest first). |
| Realtime badge | Unread count updates live when the user is connected. |
| Persist-first | A notification row is durable even if the realtime push fails. |
| Ownership | Users can only list / count / mark-read their own rows. |
| Role isolation | Students and employers receive only events relevant to their workflows; SignalR fan-out is by `UserId`, never by role broadcast. |
| Workflow triggers (existing only) | Application submitted/offer/reject/hire/accept; shift update; attendance check-in (actor is not notified for their own check-in). |
| No invented domains | Cancel / payment / reject-beyond-existing APIs are out of scope. |
| Offline catch-up | Missed pushes are recovered via REST list + unread-count after reconnect or next page load. |

**Notification types (code constants):**  
`ApplicationSubmitted`, `ApplicationOffer`, `ApplicationRejected`, `ApplicationHired`, `OfferAccepted`, `ShiftUpdated`, `AttendanceCheckIn`, plus `TestPush` for self-only diagnostics.

---

## 2. Architecture diagram

```text
┌──────────────────────┐     JWT REST      ┌─────────────────────────────┐
│  React (Vite)        │◄─────────────────►│  EarnMate.Api               │
│  NotificationBell    │                   │  NotificationController     │
│  TanStack Query      │                   │  JWT Bearer                 │
│  notificationConn.   │  WebSocket/SSE    │  NotificationHub            │
│  (SignalR client)    │◄──── hub ────────►│  /hubs/notifications        │
└──────────┬───────────┘   access_token    └───────┬─────────────────────┘
           │                                       │
           │ cache merge                           │ IHubContext → Clients.User(userId)
           ▼                                       ▼
┌──────────────────────┐               ┌─────────────────────────────┐
│ Query keys           │               │ Application layer           │
│ ['notifications']    │               │ INotificationDeliveryService│
│ unread-count / pages │               │   1) Create (persist)       │
└──────────────────────┘               │   2) Publish (best-effort)  │
                                       │ Workflow services           │
                                       │   TryDeliverAsync after OK  │
                                       └─────────────┬───────────────┘
                                                     │
                                                     ▼
                                       ┌─────────────────────────────┐
                                       │ Infrastructure              │
                                       │ NotificationRepository      │
                                       │ EF Core → dbo.Notification  │
                                       └─────────────────────────────┘
```

**Delivery sequence (happy path):**

1. Business service commits its own unit of work successfully.  
2. `TryDeliverAsync` → `DeliverToUserAsync`.  
3. `NotificationService.CreateNotificationAsync` inserts the row and `SaveChanges`.  
4. `INotificationRealtimePublisher.PublishToUserAsync` sends `ReceiveNotification` to `Clients.User(userId.ToString())`.  
5. Connected tabs for that user update TanStack cache; offline users see the row on next REST fetch.

---

## 3. Clean Architecture folder structure

```text
Backend/
  EarnMate.Domain/
    Entities/Notification/Notification.cs

  EarnMate.Application/
    Contracts/… (INotificationRepository)
    Models/DTO/ (NotificationList*, CreateNotificationRequest, NotificationRealtimeDto)
    Notifications/
      INotificationService.cs / NotificationService.cs
      INotificationDeliveryService.cs / NotificationDeliveryService.cs
      INotificationRealtimePublisher.cs
      NotificationDeliveryExtensions.cs (TryDeliverAsync)
      NotificationTypes.cs

  EarnMate.Infrastructure/
    Persistence/Configuration/NotificationConfiguration.cs
    Persistence/Migrations/20261111092419_AddNotification.cs
    Repositories/NotificationRepository.cs
    DependencyInjection.cs  → registers delivery + repository

  EarnMate.Api/
    Controllers/NotificationController.cs
    Hubs/NotificationHub.cs
    Notifications/NotificationRealtimePublisher.cs
    Program.cs  → AddSignalR, JWT OnMessageReceived, MapHub, CORS

Frontend/
  src/services/notificationConnection.ts   # singleton SignalR lifecycle
  src/services/notificationService.ts      # REST client
  src/features/notifications/
    components/ (Bell, Dropdown, List, Item)
    hooks/ (queries, query sync)
    notificationCache.ts / notificationKeys.ts / notificationNavigation.ts
    NotificationConnectionHost.tsx
  src/hooks/useNotificationConnection.ts
```

**Dependency rule:** Domain ← Application ← Infrastructure / Api. Controllers depend on Application services only (not repositories/mappers). Realtime publisher lives in Api and implements an Application abstraction so Application does not reference SignalR.

---

## 4. Notification database schema

**Table:** `dbo.Notification`

| Column | Type | Notes |
|---|---|---|
| `Id` | `int` IDENTITY PK | |
| `UserId` | `int` FK → `Users.Id` | Cascade delete |
| `Title` | `nvarchar(200)` | Required |
| `Message` | `nvarchar(1000)` | Required |
| `Type` | `nvarchar(100)` | Workflow type string |
| `ReferenceId` | `int` NULL | e.g. application / shift id |
| `ReferenceType` | `nvarchar(100)` NULL | e.g. `ShiftApplication`, `Shift` |
| `IsRead` | `bit` default `0` | |
| `ReadAt` | `datetime2` NULL | Set when marked read |
| `CreatedAt` | `datetime2` | UTC |

**Indexes:**

- `IX_Notification_UserId`
- `IX_Notification_CreatedAt`
- `IX_Notification_UserId_IsRead_CreatedAt` (list + unread filters)

---

## 5. EF Core migration

- **Migration:** `20261111092419_AddNotification`
- **Configuration:** `NotificationConfiguration` (lengths, defaults, FK cascade, indexes)
- Apply with project tooling against the Infrastructure migrations assembly (same as other EarnMate schema).

No Outbox / `ProcessedMessage` / idempotency tables exist in the current schema.

---

## 6. Notification service responsibilities

| Component | Responsibility |
|---|---|
| `NotificationService` | Validate lengths; create entity; paginated list (cap pageSize 50); unread count; mark one / mark all **scoped by `userId`**. |
| `NotificationRepository` | EF queries filtered by `UserId`; ownership-safe updates (`WHERE Id AND UserId`). |
| `NotificationDeliveryService` | **Persist then push**; swallow realtime exceptions after successful persist; return DTO for API/test. |
| `TryDeliverAsync` | Workflow helper: never throws into business transactions; logs warnings. |
| `NotificationRealtimePublisher` | `IHubContext<NotificationHub>` → `Clients.User` → `ReceiveNotification`. |
| `NotificationHub` | Authorize; abort if `UserIdentifier` missing; no client invoke methods for cross-user send. |

---

## 7. REST API endpoints

Base: `/api/v1/notifications` · **All require JWT**

| Method | Path | Behavior |
|---|---|---|
| `GET` | `/` | Paginated inbox for caller (`pageNumber`, `pageSize`). |
| `GET` | `/unread-count` | `{ unreadCount }`. |
| `PATCH` | `/{id}/read` | Mark one; **404** if not owned / missing. |
| `PATCH` | `/read-all` | Mark all unread for caller. |
| `POST` | `/test-push` | Persist + push to **caller only** (no client-supplied recipient). |

Caller identity: `ClaimTypes.NameIdentifier` (JWT `sub`).

---

## 8. SignalR Hub lifecycle

| Stage | Behavior |
|---|---|
| Map | `app.MapHub<NotificationHub>("/hubs/notifications").RequireAuthorization()` |
| Negotiate | JWT required; anonymous → 401 |
| Connect | `OnConnectedAsync` aborts if `Context.UserIdentifier` empty |
| User mapping | Default `IUserIdProvider` → `NameIdentifier` string |
| Server push | Only via `IHubContext` from delivery service |
| Disconnect | Connection removed from hub group/user map; other tabs unaffected |
| Scale-out | In-process hub today; **Azure SignalR Service** required for multi-instance sticky fan-out |

---

## 9. JWT authentication and user identification

1. Login issues JWT with `sub` = user id.  
2. REST: `Authorization: Bearer …`.  
3. Hub: browser WebSocket cannot set custom headers → JS client puts token in `?access_token=` during negotiate/connect.  
4. `JwtBearerEvents.OnMessageReceived` copies `access_token` **only** when path starts with `/hubs/notifications`.  
5. SignalR `Clients.User(id)` matches that `sub` string.  
6. Frontend redacts `access_token` from SignalR logs (`RedactingSignalRLogger`).

---

## 10. React connection lifecycle

`notificationConnection.ts` singleton:

1. `startNotificationConnection` — requires token + `sub`; consumer counting for StrictMode.  
2. Reuses connection when same user already Connected/Connecting/Reconnecting.  
3. Rebuilds on user change; `withAutomaticReconnect()`.  
4. Single hub `.on('ReceiveNotification')`; app code uses `subscribeReceiveNotification`.  
5. `stopNotificationConnection({ force })` on logout / 401 path; `hub.off` + null instance.  
6. `NotificationConnectionHost` mounts under auth shell → `useNotificationConnection` + `useNotificationQuerySync`.  
7. On `reconnected`, invalidate notification queries for offline catch-up.  
8. `earnmate:session-ended` / logout clears TanStack notification keys.

---

## 11. Server-to-client communication

```text
Server                          Client(s) for UserId = N
──────                          ───────────────────────
PublishToUserAsync(N, dto)
  → Clients.User("N")
  → SendAsync("ReceiveNotification", dto)

Tab A HubConnection  ──on──►  applyRealtimeNotification(qc)
Tab B HubConnection  ──on──►  applyRealtimeNotification(qc')  // separate JS heap
Phone (offline)      ──────►  (no push; REST later)
```

Payload shape mirrors list item fields used by the UI (`id`, `title`, `message`, `type`, refs, `isRead`, `createdAt`).

---

## 12. Multiple tabs and devices

| Concern | Current design |
|---|---|
| Same user, many connections | SignalR `Clients.User` fans out to all connections with that `UserIdentifier`. |
| Separate QueryClients | Each browser tab has its own memory cache; each merges independently. |
| Mark-read consistency | Optimistic cache update + REST; other tabs refresh on next invalidate/refetch (no cross-tab broadcast channel yet). |
| Devices | Same JWT subject → same user mapping; offline devices catch up via REST. |

---

## 13. Offline notification handling

1. Persist always happens before push.  
2. If offline or push fails: row remains; unread count correct on next `GET`.  
3. After SignalR `reconnected`, frontend invalidates `notificationKeys.all`.  
4. There is **no** guaranteed at-least-once realtime delivery and **no** outbox retry worker.

---

## 14. TanStack Query integration

| Key | Purpose |
|---|---|
| `['notifications']` | Root prefix |
| `['notifications', 'unread-count']` | Badge |
| `['notifications', page, pageSize]` | Paginated lists |

`applyRealtimeNotification`:

- Dedupes by `id`.  
- Prepends to page 1; bumps `totalCount` on deeper pages.  
- Increments unread when `!isRead`.  

Mutations call REST then `markNotificationReadInCache` / `markAllNotificationsReadInCache`.

---

## 15. Transaction handling

**Current:**

- Workflow business commit and notification insert are **not** one shared DB transaction (workflows often use stored procs / separate saves).  
- After business success, `TryDeliverAsync` opens a new persist path.  
- If notification insert fails after business success → user misses the notice (logged via TryDeliver).  
- If insert succeeds and push fails → inbox OK, live badge delayed until poll/reconnect.

**Desired (not built):** shared transaction or Outbox row written in the **same** commit as the business change.

---

## 16. Transactional Outbox — status

| Item | Status |
|---|---|
| Outbox table | **Not in codebase** |
| Background dispatcher | **Not implemented** |
| Idempotent publish keys | **Not implemented** |
| Architecture decision | Proposed earlier; **awaiting implementation approval** |

**Until then:** persist-then-push with swallowed SignalR errors is the operational model.

---

## 17. Error handling and retries

| Layer | Strategy |
|---|---|
| Workflow → delivery | `TryDeliverAsync` catch-all; business result unchanged |
| Delivery → SignalR | Log warning; still return persisted DTO |
| SignalR client | `withAutomaticReconnect()` (default back-off) |
| REST | Standard API `ApiResponse` + HTTP status (401/400/404) |
| Outbox retries | N/A (not implemented) |
| Duplicate push | Client cache dedupe by notification `id` |

---

## 18. Security

- Hub and REST require authentication.  
- No hub methods that accept a target user id from the client.  
- Mark-read is ownership-filtered (cross-user → 404).  
- `test-push` is self-only.  
- CORS: explicit localhost Vite origins + `AllowCredentials` (not `AllowAnyOrigin`).  
- JWT query token scoped to `/hubs/notifications` only.  
- Cascade delete on user removal.  
- Avoid logging raw `access_token` (server request path without query; client redaction).

---

## 19. Testing

See **Verification results** below. Automated coverage in this pass used REST + Node SignalR clients + a small TanStack cache script. Browser UI scenarios that were not re-executed are marked SKIP.

Recommended future tests:

- Integration tests with `WebApplicationFactory` + TestServer SignalR.  
- Fault injection for `INotificationRealtimePublisher`.  
- Playwright multi-tab mark-read sync.  
- Outbox dispatcher tests when implemented.

---

## 20. Scaling and Azure deployment considerations

| Topic | Guidance |
|---|---|
| Multi-instance API | Use **Azure SignalR Service** (or Redis backplane); sticky sessions alone are insufficient for `Clients.User` across nodes. |
| Connection count | Azure SignalR units scale concurrent connections; monitor negotiate failures. |
| SQL | Composite index already supports unread + recent lists; archive/partition if inbox grows large. |
| App Service / Container Apps | Terminate WebSockets correctly; enable ARR affinity only as a stopgap before Azure SignalR. |
| Secrets | JWT signing key in Key Vault; never commit. |
| Outbox worker | Hosted Service or Azure Functions timer/queue when Outbox is added; keep publishers idempotent. |
| Observability | Metrics: persist success, push failure, hub connect/disconnect, unread latency. |
| Front door / CDN | Do not cache hub negotiate; WebSocket upgrade must reach the app/SignalR service. |

---

# Verification results (executed 2026-11-11)

## Builds

| Target | Result | Notes |
|---|---|---|
| Backend `EarnMate.Api` | **Succeeded** | NU1903 AutoMapper advisory warning |
| Frontend `tsc -b && vite build` | **Failed** | Pre-existing errors unrelated to notifications: `RegisterPage.tsx` unused `Role`; `validation.ts` unused `password`; `PostShiftPage.tsx` missing `setUrgent` |
| Notification frontend modules | No notification-path errors reported in the full `tsc` failure set | |

## Backend tests (executed against `http://localhost:5011`)

| ID | Case | Result |
|---|---|---|
| BE-01 | Notification creation (`POST …/test-push` + DB count) | **PASS** |
| BE-02 | User-specific retrieval (student sees own id; employer does not) | **PASS** (re-run after first flaky PowerShell compare; API correct) |
| BE-03 | Ownership authorization (employer mark-read on student id → 404) | **PASS** |
| BE-04 | Unread count | **PASS** |
| BE-05 | Mark as read | **PASS** |
| BE-06 | Mark all as read | **PASS** |
| BE-07 | Anonymous SignalR negotiate rejected (401) | **PASS** |
| BE-07b | Authenticated SignalR connect | **PASS** |
| BE-08/09 | User-specific delivery to two concurrent student connections | **PASS** |
| BE-10a | Persist succeeds with no hub subscribers | **PASS** |
| BE-10b | Forced SignalR transport failure | **SKIP** — no fault-injection hook |
| BE-11 | Outbox retry / duplicate handling | **SKIP** — Outbox not implemented |

## Frontend / client tests

| ID | Case | Result |
|---|---|---|
| FE-cache | TanStack dedupe + clear helpers (Node script) | **PASS** |
| FE-10 | Student/Employer SignalR isolation | **PASS** (same Node run as BE-08/09) |
| FE-01 | SignalR connection start | **PASS** (authenticated connect in Node; React host not re-driven in browser this run) |
| FE-02 | Connection failure UI | **SKIP** — not automated |
| FE-03 | Automatic reconnection UI | **SKIP** — config present (`withAutomaticReconnect`), drop not exercised |
| FE-04 | Event listener cleanup | **SKIP** — code review only (`hub.off` on stop/close) |
| FE-05/06 | Bell + unread UI | **SKIP** — not re-run in browser this session |
| FE-07 | Mark-as-read UI | **SKIP** — REST verified; UI mutation path not browser-tested this run |
| FE-08 | Logout cleanup | **SKIP** — code review (`stopNotificationConnection` + cache clear + session event) |
| FE-09 | Multiple browser tabs | **SKIP as true multi-tab** — simulated via two SignalR clients sharing JWT |

---

# Remaining issues and technical debt

1. **Transactional Outbox not implemented** — business commit and notification persist can diverge; no retry dispatcher.  
2. **Push failures are silent to the caller** — correct for UX durability, but ops lacks alerting/metrics.  
3. **No automated fault injection** for SignalR publish failures.  
4. **Frontend production build blocked** by unrelated TypeScript errors (`RegisterPage`, `validation`, `PostShiftPage`).  
5. **Cross-tab mark-read** does not sync live without refetch (no `BroadcastChannel`).  
6. **`test-push` endpoint** should be disabled or tightly restricted in production.  
7. **AutoMapper NU1903** vulnerability advisory on Application project.  
8. **UTC `createdAt` without `Z`** historically caused relative-time skew in UI (parser guard should treat bare as UTC).  
9. **Single-node SignalR** — not multi-instance ready without Azure SignalR / backplane.  
10. **Limited automated UI/E2E** for bell, reconnect, and logout paths.  
11. **Demo `IDemoNotificationService` rename** exists to avoid DI ambiguity — keep naming discipline.  
12. **No cancel/payment notification hooks** by design (features absent).

---

# Interview preparation — 15 senior questions & answers

### 1. Why SignalR instead of raw WebSockets?

SignalR adds negotiate, transport fallback (WebSockets → SSE → Long Polling), reconnect, and a hub abstraction with `Clients.User` / groups. You still need to understand WebSockets underneath for scale, proxies, and sticky sessions, but the programming model and JWT negotiate story are far simpler for an app like EarnMate.

### 2. How does SignalR map a connection to a user?

By default, `Context.UserIdentifier` comes from `ClaimTypes.NameIdentifier`. JWT `sub` must map to that claim. `Clients.User(userId)` then targets every connection for that identifier. If `sub` is missing or wrong, connects abort or messages never arrive.

### 3. Browser WebSockets cannot set Authorization headers — how do you authenticate hubs?

The JS client passes the JWT as `access_token` query string. `JwtBearerEvents.OnMessageReceived` copies it into `context.Token` **only** for hub paths. Never accept `access_token` on arbitrary REST routes. Avoid logging full request URLs that include the token.

### 4. Persist-then-push vs push-then-persist?

Persist-first guarantees the inbox survives realtime outages. Push-first risks “toast without history.” EarnMate persists first, then best-effort push. The trade-off is possible inbox without live toast until reconnect/refetch.

### 5. What problem does the Transactional Outbox solve?

Dual-write: updating business state and notifying another system (SignalR, queue, email) cannot be atomically consistent without a shared transaction or outbox. Outbox writes an “emit this event” row in the **same** DB transaction as the business change; a background worker publishes and marks processed, giving at-least-once delivery with idempotent consumers.

### 6. Why not add RabbitMQ/Kafka on day one for notifications?

For single-user in-app inbox on one API instance, SignalR + SQL is enough. A broker adds ops cost. Introduce a queue when you need fan-out to workers, email SMS, multi-service consumers, or durable retry independent of the web process — often after Outbox exists.

### 7. How do you handle at-least-once delivery and duplicates?

Producers may retry; consumers must be idempotent (dedupe by notification id / outbox message id). EarnMate’s frontend cache skips duplicate ids. Without Outbox, server-side retry of push is limited; REST remains the source of truth.

### 8. What breaks when you scale to multiple API instances?

In-memory SignalR only knows local connections. `Clients.User` on instance A will not reach a socket on instance B. Fix with Azure SignalR Service (recommended on Azure) or a Redis backplane, plus correct sticky configuration during migrate.

### 9. How is ownership enforced end-to-end?

Every query/update includes `UserId` from the JWT, not from the client body. Cross-user mark-read returns 404 (no existence leak preferred as 403 in some designs). Hub never accepts a target user from the client; only server-side delivery uses recipient ids from trusted workflow code.

### 10. Difference between event-driven architecture and “calling SignalR from a service”?

Event-driven: domain events are committed (often via Outbox) and multiple independent handlers react. Direct SignalR publish couples the use case to realtime transport. EarnMate is closer to a delivery service façade (`INotificationDeliveryService`) invoked after success — a step toward events, not full EDA yet.

### 11. How should background processing look for Outbox?

A hosted service polls `WHERE ProcessedAt IS NULL`, publishes, then marks processed in a new transaction. Use `UPDLOCK, READPAST` or a lease column to avoid double-dispatch across instances. Cap batch size; exponential backoff on poison messages; dead-letter after N failures.

### 12. How does the React client avoid leaked listeners and StrictMode double-mount issues?

Singleton connection, consumer counting, one hub handler forwarding to a `Set` of subscribers, and cleanup that `off`s and stops when the last consumer leaves or logout forces stop. Query sync effects return unsubscribe functions.

### 13. Offline and reconnect strategy?

Do not rely on SignalR alone. Persist server-side; on `onreconnected`, invalidate queries; badge/list refetch restores truth. Optional: version cursor / `since` API for large inboxes.

### 14. Security pitfalls specific to realtime notifications?

Token in query string (logs, referrers); overly broad CORS; client-chosen recipient ids; group names derived from unsanitized input; logging payloads with PII; leaving debug push endpoints enabled in production.

### 15. How would you prove reliability in an interview / design review?

State the failure modes: DB down, hub down, multi-instance miss, duplicate push, offline client. Show which are handled (persist-first, authz tests, multi-connection fan-out) and which are debt (Outbox, metrics, Azure SignalR). Reliability is a matrix of failure modes vs mitigations — not a claim that “SignalR is reliable.”

---

## Appendix — Workflow hook points (existing)

| Service | Events notified |
|---|---|
| `StudentApplicationService` | Submit / accept-offer paths |
| `CandidateListService` | Offer / reject / hire (and related) |
| `ShiftService.UpdateAsync` | Shift updated → assignees |
| `EmployerRosterService` | Check-in → relevant party (not the actor) |

---

*Document generated for EarnMate notification verification. Do not treat SKIP items as PASS.*
