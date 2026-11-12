# EarnMate നോട്ടിഫിക്കേഷൻ — ബിഗിനർ ടെസ്റ്റിംഗ് ഗൈഡ് (മലയാളം)

ഈ ഡോക്കുമെന്റ് **മാനുവൽ ടെസ്റ്റ്** ചെയ്യാൻ മാത്രമുള്ളതാണ്. കോഡ് മാറ്റങ്ങളോ ഓട്ടോമേറ്റഡ് ടെസ്റ്റ് റൺ ചെയ്യലോ ഇവിടെ ഇല്ല.

**ആരുടെ വേണ്ടി:** നോട്ടിഫിക്കേഷൻ / API / SignalR പുതിയവർ  
**ലക്ഷ്യം:** Backend API, SignalR ബെൽ UI, offline catch-up, frontend അവസ്ഥകൾ — ഓരോന്നും സ്റ്റെപ്പ് ബൈ സ്റ്റെപ്പ് പരിശോധിക്കുക

---

## ആദ്യം അറിയേണ്ട കാര്യങ്ങൾ

| കാര്യം | വിവരം |
|---|---|
| API ബേസ് URL (ലോക്കൽ) | `http://localhost:5011` |
| Frontend (Vite) | സാധാരണയായി `http://localhost:5173` |
| ലോഗിൻ API | `POST /api/v1/auth/login` |
| നോട്ടിഫിക്കേഷൻ API | `/api/v1/notifications` (എല്ലാം **JWT** വേണം) |
| SignalR Hub | `http://localhost:5011/hubs/notifications` |

**ടൂളുകൾ (ഏതെങ്കിലും ഒന്ന്):**

- Swagger / Postman / Thunder Client / browser DevTools  
- അല്ലെങ്കിൽ PowerShell `Invoke-RestMethod`

**പ്രധാന ഓർമ്മ:**  
`POST /test-push` നിങ്ങളുടെ **സ്വന്തം** അക്കൗണ്ടിലേക്ക് മാത്രമേ നോട്ടിഫിക്കേഷൻ ഉണ്ടാക്കൂ. മറ്റൊരു യൂസറുടെ id body-യിൽ കൊടുക്കാൻ ഈ endpoint അനുവദിക്കുന്നില്ല.

---

## തയ്യാറെടുപ്പ്

### 1) API സ്റ്റാർട്ട് ചെയ്യുക

Backend ഫോൾഡറിൽ:

```text
dotnet run --project EarnMate.Api --launch-profile http
```

**പ്രതീക്ഷ:** ടെർമിനലിൽ `Now listening on: http://localhost:5011` കാണണം.

### 2) Frontend സ്റ്റാർട്ട് ചെയ്യുക

Frontend ഫോൾഡറിൽ `VITE_API_BASE_URL=http://localhost:5011` സെറ്റ് ചെയ്ത് Vite റൺ ചെയ്യുക.

**പ്രതീക്ഷ:** ബ്രൗസറിൽ ലോഗിൻ പേജ് തുറക്കും.

### 3) രണ്ട് ടെസ്റ്റ് യൂസറുകൾ

രണ്ട് അക്കൗണ്ട് വേണം (ഉദാ: student + employer).  
ഓരോരുത്തർക്കും പ്രത്യേക ടോക്കൺ എടുക്കുക.

---

## ഭാഗം A — Login: JWT ടോക്കൺ എടുക്കുക

### Endpoint

```http
POST http://localhost:5011/api/v1/auth/login
Content-Type: application/json
```

### Sample request body

```json
{
  "email": "student01@earnmate.test",
  "password": "Password@123"
}
```

*(നിങ്ങളുടെ സീഡ് ഡാറ്റയിലെ യഥാർത്ഥ ഇമെയിൽ/പാസ്‌വേഡ് ഉപയോഗിക്കുക.)*

### പ്രതീക്ഷിക്കുന്നത്

- HTTP **200**
- Response-ൽ `data.token` (JWT) ഉണ്ടാകും  
- `data.userId` — അടുത്ത ടെസ്റ്റുകൾക്ക് ഉപയോഗപ്രദം

എല്ലാ notification API കാളുകളിലും ഹെഡർ ഇടുക:

```http
Authorization: Bearer <PASTE_TOKEN_HERE>
```

Student ടോക്കൺ = **Token A**  
Employer ടോക്കൺ = **Token B** എന്ന് കുറിച്ചുവെക്കുക.

---

## ഭാഗം B — Backend API മാനുവൽ ടെസ്റ്റുകൾ

---

### B1) നോട്ടിഫിക്കേഷൻ ഉണ്ടാക്കുക (Create)

EarnMate-ൽ ഡെവ്/ടെസ്റ്റിനായി സെൽഫ്-പുഷ് endpoint ഉണ്ട്. **Body വേണ്ട** — ലോഗിൻ ചെയ്ത യൂസറിലേക്ക് തന്നെ സേവ് + SignalR പുഷ് ചെയ്യും.

#### Endpoint

```http
POST http://localhost:5011/api/v1/notifications/test-push
Authorization: Bearer <Token A>
```

#### Request body

ഇല്ല (empty). Content-Type ആവശ്യമില്ല.

#### പ്രതീക്ഷിക്കുന്നത്

- HTTP **200**
- `success: true`
- `message`: `"Test notification delivered."` പോലുള്ളത്
- `data` ഉദാഹരണം:

```json
{
  "id": 21,
  "title": "Test notification",
  "message": "SignalR delivery check for your account.",
  "type": "TestPush",
  "referenceId": null,
  "referenceType": null,
  "isRead": false,
  "createdAt": "2026-11-11T10:26:13.6766789Z"
}
```

**നോട്ട് ചെയ്യുക:** `data.id` — അടുത്ത ടെസ്റ്റുകൾക്ക് വേണം (ഉദാ: `21`).

**പാസ് അർത്ഥം:** ഡാറ്റാബേസിൽ നിങ്ങളുടെ യൂസറിന് ഒരു പുതിയ വരി സേവ് ആയി.

---

### B2) യൂസർ-സ്പെസിഫിക് ലിസ്റ്റ് (GET — സ്വന്തം inbox മാത്രം)

#### Endpoint

```http
GET http://localhost:5011/api/v1/notifications?pageNumber=1&pageSize=20
Authorization: Bearer <Token A>
```

#### Request body

ഇല്ല.

#### പ്രതീക്ഷിക്കുന്നത്

- HTTP **200**
- `data.totalCount` ≥ 1
- `data.items` അറേയിൽ B1-ലെ `id` കാണണം
- ഓരോ ഐറ്റത്തിലും `title`, `message`, `type`, `isRead`, `createdAt` ഉണ്ടാകും

ഇപ്പോൾ **Token B** കൊണ്ട് അതേ GET ആവർത്തിക്കുക:

```http
GET http://localhost:5011/api/v1/notifications?pageNumber=1&pageSize=20
Authorization: Bearer <Token B>
```

#### പ്രതീക്ഷിക്കുന്നത്

- HTTP **200**
- Token A-യുടെ `test-push` `id` **Token B ലിസ്റ്റിൽ ഇല്ല**

**പാസ് അർത്ഥം:** ഓരോ യൂസറും സ്വന്തം നോട്ടിഫിക്കേഷനുകൾ മാത്രമേ കാണൂ.

---

### B3) Ownership authorization (മറ്റൊരാളുടെ നോട്ടിഫിക്കേഷൻ)

Student (Token A) ഉണ്ടാക്കിയ നോട്ടിഫിക്കേഷൻ id = ഉദാ. `21`.  
Employer (Token B) അത് read ആക്കാൻ ശ്രമിക്കുക.

#### Endpoint

```http
PATCH http://localhost:5011/api/v1/notifications/21/read
Authorization: Bearer <Token B>
```

*( `21` നിങ്ങളുടെ യഥാർത്ഥ id ആക്കുക.)*

#### Request body

ഇല്ല.

#### പ്രതീക്ഷിക്കുന്നത്

- HTTP **404**
- പോലുള്ള മെസേജ്: `"Notification was not found."`

**പാസ് അർത്ഥം:** മറ്റൊരാളുടെ inbox മാറ്റാൻ കഴിയില്ല. (404 = “നിങ്ങൾക്ക് അത് ഇല്ല” എന്ന സുരക്ഷാ രീതി.)

---

### B4) Unread count

#### Endpoint

```http
GET http://localhost:5011/api/v1/notifications/unread-count
Authorization: Bearer <Token A>
```

#### Request body

ഇല്ല.

#### പ്രതീക്ഷിക്കുന്നത്

- HTTP **200**
- ഉദാഹരണം:

```json
{
  "success": true,
  "data": {
    "unreadCount": 3
  }
}
```

`unreadCount` ഒരു നമ്പർ ആയിരിക്കണം (അൺറീഡ് ഉണ്ടെങ്കിൽ ≥ 1).

**ടിപ്പ്:** B1 വീണ്ടും വിളിച്ചാൽ count കൂടണം (പുതിയത് `isRead: false` ആയതുകൊണ്ട്).

---

### B5) Mark as read (ഒരെണ്ണം)

#### Endpoint

```http
PATCH http://localhost:5011/api/v1/notifications/21/read
Authorization: Bearer <Token A>
```

*(സ്വന്തം unread id ഉപയോഗിക്കുക.)*

#### Request body

ഇല്ല.

#### പ്രതീക്ഷിക്കുന്നത്

- HTTP **200**
- `data` പോലുള്ളത്: `{ "id": 21, "isRead": true }`
- വീണ്ടും `GET .../unread-count` ചെയ്താൽ count **1 കുറയണം**
- `GET .../notifications` ൽ ആ ഐറ്റം `isRead: true`, `readAt` നിറഞ്ഞിരിക്കും

#### ഓപ്ഷണൽ: Mark all as read

```http
PATCH http://localhost:5011/api/v1/notifications/read-all
Authorization: Bearer <Token A>
```

**പ്രതീക്ഷ:** HTTP 200; അതിനു ശേഷം unread-count = `0`.

---

## ഭാഗം C — SignalR + ബെൽ UI (Frontend)

ഇവിടെ APIയും Frontend-ഉം ഒരുമിച്ച് റൺ ആയിരിക്കണം.

### C1) API + Frontend സ്റ്റാർട്ട്

മുകളിലെ തയ്യാറെടുപ്പ് പോലെ രണ്ടും ഓടിക്കുക.

### C2) ലോഗിൻ ശേഷം ബെൽ ഐക്കൺ

1. ബ്രൗസറിൽ frontend തുറക്കുക (`http://localhost:5173`).  
2. Student അല്ലെങ്കിൽ Employer ആയി ലോഗിൻ ചെയ്യുക.  
3. ഹെഡറിൽ **🔔 ബെൽ** ഐക്കൺ കാണണം.

**പ്രതീക്ഷ:** ലോഗിൻ കഴിഞ്ഞാൽ ബെൽ കാണാം. അൺറീഡ് ഉണ്ടെങ്കിൽ ബെല്ലിൽ ചെറിയ **badge നമ്പർ** (ഉദാ: `1`, `2`, അല്ലെങ്കിൽ `9+`).

### C3) ക്ലിക്ക് → dropdown

1. ബെൽ ക്ലിക്ക് ചെയ്യുക.  
2. “Notifications” എന്ന തലക്കെട്ടുള്ള ഡ്രോപ്പ്‌ഡൗൺ തുറക്കണം.  
3. ലിസ്റ്റിൽ title + message + സമയം കാണാം.  
4. അൺറീഡ് ഉണ്ടെങ്കിൽ **Mark all read** ബട്ടൺ കാണാം.

**പ്രതീക്ഷ:** APIയിൽ ഉണ്ടായിരുന്ന നോട്ടിഫിക്കേഷനുകൾ UIയിലും കാണും.

### C4) Real-time push (മറ്റൊരു സെഷൻ / ടാബ്)

ലക്ഷ്യം: ഒരു ടാബ് തുറന്നിരിക്കെ പുതിയ നോട്ടിഫിക്കേഷൻ **പേജ് റിഫ്രഷ് ഇല്ലാതെ** വരണം.

**രീതി 1 — അതേ യൂസർ, രണ്ട് വഴി**

1. **ടാബ് 1:** frontend-ൽ യൂസർ A ലോഗിൻ; ബെൽ തുറന്ന് വെക്കുക (അല്ലെങ്കിൽ ബെൽ കാണുന്ന പേജ്).  
2. **ടാബ് 2 / Postman:** അതേ യൂസർ A-യുടെ Token കൊണ്ട്  

```http
POST http://localhost:5011/api/v1/notifications/test-push
Authorization: Bearer <Token A>
```

3. **ടാബ് 1 നോക്കുക** (റിഫ്രഷ് ചെയ്യാതെ).

**പ്രതീക്ഷ:**

- ബെൽ badge ഉടൻ കൂടുക  
- ഡ്രോപ്പ്‌ഡൗൺ തുറന്നിരുന്നാൽ മുകളിൽ പുതിയ “Test notification” വരിക  
- DevTools → Network-ൽ `/hubs/notifications` negotiate/WebSocket കണക്ഷൻ ഉണ്ടായിരിക്കും

**രീതി 2 — രണ്ട് യൂസറുകൾ (യഥാർത്ഥ workflow)**

1. Employer ടാബ് തുറന്ന് ബെൽ നോക്കുക.  
2. മറ്റൊരു ബ്രൗസർ/ടാബിൽ Student ലോഗിൻ ചെയ്ത് ഒരു ഷിഫ്റ്റിലേക്ക് **Apply** ചെയ്യുക (യഥാർത്ഥ ബിസിനസ് ഫ്ലോ).  
3. Employer ടാബിൽ റിഫ്രഷ് ഇല്ലാതെ പുതിയ `ApplicationSubmitted` നോട്ടിഫിക്കേഷൻ വരണം.

**കുറിപ്പ്:** `test-push` സ്വയം മാത്രം; മറ്റൊരാൾക്ക് പുഷ് ചെയ്യാൻ workflow (apply/offer തുടങ്ങിയവ) ഉപയോഗിക്കുക.

---

## ഭാഗം D — Offline catch-up (TanStack Query)

ലക്ഷ്യം: ഓൺലൈൻ ഇല്ലാത്തപ്പോൾ വന്ന നോട്ടിഫിക്കേഷനുകൾ, തിരിച്ചു കണക്ട് ആയാൽ **REST വഴി** ലോഡ് ആകണം.

### സ്റ്റെപ്പുകൾ (ലളിതം)

1. യൂസർ A frontend-ൽ ലോഗിൻ ചെയ്യുക; ബെൽ/badge നോക്കുക.  
2. **Offline ആക്കുക** — DevTools → Network → **Offline** (അല്ലെങ്കിൽ Wi‑Fi ഓഫ്).  
   - SignalR കണക്ഷൻ നഷ്ടപ്പെടും; ബെൽ live പുഷ് വരില്ല.  
3. മറ്റൊരു ടൂളിൽ (Postman) Token A കൊണ്ട് 1–2 തവണ:

```http
POST http://localhost:5011/api/v1/notifications/test-push
Authorization: Bearer <Token A>
```

   *(API സെർവർ ഇപ്പോഴും ഓടണം; ബ്രൗസർ മാത്രമാണ് offline.)*

4. ബ്രൗസർ വീണ്ടും **Online** ആക്കുക.  
5. കുറച്ച് നിമിഷം കാത്തിരിക്കുക — SignalR **reconnected** ആകുമ്പോൾ ആപ്പ് notification queries **invalidate** ചെയ്ത് REST റീഫെച്ച് ചെയ്യും.  
6. ആവശ്യമെങ്കിൽ ബെൽ ക്ലിക്ക് ചെയ്ത് ലിസ്റ്റ് നോക്കുക / പേജ് ഒരിക്കൽ soft refresh.

### പ്രതീക്ഷിക്കുന്നത്

- Offline സമയത്ത് ഉണ്ടാക്കിയ നോട്ടിഫിക്കേഷനുകൾ പിന്നീട് ലിസ്റ്റിൽ കാണും  
- Unread badge ശരിയായ എണ്ണം കാണിക്കും  
- “നഷ്ടപ്പെട്ട” live toast-ന് പകരം **ഡാറ്റാബേസ് + GET** ആണ് സത്യം

**പാസ് അർത്ഥം:** Persist-first ഡിസൈൻ ശരിയാണ് — പുഷ് മിസ്സായാലും inbox നഷ്ടപ്പെടില്ല.

---

## ഭാഗം E — Frontend UI അവസ്ഥകൾ

### E1) Empty state (കാലി inbox)

**എങ്ങനെ ടെസ്റ്റ് ചെയ്യാം**

- പുതിയ യൂസർ / unread+read ഒന്നുമില്ലാത്ത അക്കൗണ്ട്, അല്ലെങ്കിൽ  
- എല്ലാം വായിച്ച് ലിസ്റ്റ് ശൂന്യമാണെന്ന് ഉറപ്പാക്കുക (ഡാറ്റ അനുസരിച്ച്)

ബെൽ ക്ലിക്ക് ചെയ്യുക.

**പ്രതീക്ഷ:** ഡ്രോപ്പ്‌ഡൗൺ തുറക്കും; ലിസ്റ്റിൽ ഐറ്റങ്ങൾ ഇല്ല. UI ടെക്സ്റ്റ്:

- **“You’re all caught up”**
- താഴെ: **“New shift updates will show up here.”**

Unread = 0 ആണെങ്കിൽ “Mark all read” ബട്ടൺ സാധാരണയായി കാണില്ല.

### E2) Loading state

**എങ്ങനെ ടെസ്റ്റ് ചെയ്യാം**

1. DevTools → Network → **Slow 3G** (അല്ലെങ്കിൽ notifications request-ന് throttle).  
2. ബെൽ ക്ലിക്ക് ചെയ്യുക (ആദ്യ തവണ ലിസ്റ്റ് ഫെച്ച് ആകുമ്പോൾ).

**പ്രതീക്ഷ:** ഡാറ്റ വരും മുമ്പ് **pulse/skeleton** ലോഡിംഗ് വരികൾ (3 വരി പോലുള്ള placeholder). സ്പിന്നർ അല്ല — ചാരനിറത്തിലുള്ള ആനിമേറ്റഡ് ബോക്സുകൾ. ഡാറ്റ വന്നാൽ യഥാർത്ഥ ലിസ്റ്റ് കാണും.

### E3) Read vs Unread ദൃശ്യ വ്യത്യാസം

ഒരു unread നോട്ടിഫിക്കേഷൻ ഉണ്ടാക്കുക (`test-push`), ബെൽ തുറക്കുക.

**Unread-ൽ പ്രതീക്ഷിക്കുന്നത്**

- വരിയുടെ പശ്ചാത്തലം ഇളം ബ്രാൻഡ് ടിന്റ് (`bg-brand-50` പോലുള്ളത്)  
- ടൈറ്റിൽ **കൂടുതൽ ബോൾഡ്**  
- ടൈറ്റിലിനടുത്ത് ചെറിയ **നീല/ബ്രാൻഡ് ഡോട്ട്**  
- ബെൽ badge-ൽ എണ്ണം

അതേ ഐറ്റം ക്ലിക്ക് ചെയ്ത് mark-as-read ആക്കുക (അല്ലെങ്കിൽ API `PATCH .../read`).

**Read ആയതിനു ശേഷം പ്രതീക്ഷ**

- പശ്ചാത്തലം വെള്ള / സാധാരണ  
- ടൈറ്റിൽ അത്ര ബോൾഡ് അല്ല  
- ഡോട്ട് മാറും  
- badge എണ്ണം കുറയും

---

## PowerShell കമാൻഡുകൾ — ഓരോന്നും **എന്തുകൊണ്ട്**

API `http://localhost:5011`-ൽ ഓടട്ടെ. PowerShell-ൽ ഒന്നിനു പുറകെ ഒന്ന് റൺ ചെയ്യുക.

### Login (എന്തുകൊണ്ട്: ആരാണെന്ന് JWT തെളിയിക്കാൻ)

```powershell
$login = Invoke-RestMethod -Method Post -Uri "http://localhost:5011/api/v1/auth/login" -ContentType "application/json" -Body (@{ email="student01@earnmate.test"; password="Password@123" } | ConvertTo-Json)
$token = $login.data.token
$headers = @{ Authorization = "Bearer $token" }
$userId = $login.data.userId
```

### Create / test-push (എന്തുകൊണ്ട്: സേവ് + ലൈവ് പുഷ് സ്വയം മാത്രം)

```powershell
$created = Invoke-RestMethod -Method Post -Uri "http://localhost:5011/api/v1/notifications/test-push" -Headers $headers
$id = $created.data.id
$created | ConvertTo-Json -Depth 5
```

### SQL നോക്കുക (എന്തുകൊണ്ട്: DB ആണ് സത്യം; SignalR അല്ല)

```powershell
sqlcmd -S localhost -d EarnMate -E -C -Q "SELECT TOP 5 Id, UserId, Title, Type, IsRead FROM dbo.Notification WHERE UserId=$userId ORDER BY Id DESC"
```

### List (എന്തുകൊണ്ട്: ഹിസ്റ്ററി / offline catch-up REST വഴി)

```powershell
Invoke-RestMethod -Method Get -Uri "http://localhost:5011/api/v1/notifications?pageNumber=1&pageSize=20" -Headers $headers | ConvertTo-Json -Depth 6
```

### Unread count (എന്തുകൊണ്ട്: ബെൽ badge നമ്പർ)

```powershell
(Invoke-RestMethod -Method Get -Uri "http://localhost:5011/api/v1/notifications/unread-count" -Headers $headers).data.unreadCount
```

### Mark as read (എന്തുകൊണ്ട്: ക്ലിക്ക് ചെയ്താൽ IsRead മാറ്റാൻ)

```powershell
Invoke-RestMethod -Method Patch -Uri "http://localhost:5011/api/v1/notifications/$id/read" -Headers $headers | ConvertTo-Json -Depth 5
```

### Ownership 404 (എന്തുകൊണ്ട്: മറ്റൊരാളുടെ inbox തൊടാൻ പാടില്ല)

```powershell
$loginB = Invoke-RestMethod -Method Post -Uri "http://localhost:5011/api/v1/auth/login" -ContentType "application/json" -Body (@{ email="employer@earnmate.test"; password="Password@123" } | ConvertTo-Json)
$headersB = @{ Authorization = "Bearer $($loginB.data.token)" }
try { Invoke-WebRequest -Method Patch -Uri "http://localhost:5011/api/v1/notifications/$id/read" -Headers $headersB -UseBasicParsing } catch { "Status = $([int]$_.Exception.Response.StatusCode)  (404 expect ചെയ്യുക)" }
```

### Mark all read (എന്തുകൊണ്ട്: മുഴുവൻ badge ക്ലിയർ)

```powershell
Invoke-RestMethod -Method Patch -Uri "http://localhost:5011/api/v1/notifications/read-all" -Headers $headers | ConvertTo-Json -Depth 5
```

### Live push (എന്തുകൊണ്ട്: SignalR + TanStack — F5 ഇല്ലാതെ ബെൽ)

Frontend-ൽ അതേ യൂസർ ലോഗിൻ ആയി ബെൽ കാണിച്ച് വെച്ച് വീണ്ടും:

```powershell
Invoke-RestMethod -Method Post -Uri "http://localhost:5011/api/v1/notifications/test-push" -Headers $headers | ConvertTo-Json -Depth 5
```

കൂടുതൽ “why” വിശദീകരണം: `NOTIFICATION_BEGINNER_GUIDE.md` → **Commands to run — and why**.

---

## പെട്ടെന്നുള്ള API ചീറ്റ് ഷീറ്റ്

| ടെസ്റ്റ് | Method + URL | Body | Auth |
|---|---|---|---|
| Login | `POST /api/v1/auth/login` | `{ "email", "password" }` | ഇല്ല |
| Create (test) | `POST /api/v1/notifications/test-push` | ഇല്ല | Bearer |
| List | `GET /api/v1/notifications?pageNumber=1&pageSize=20` | ഇല്ല | Bearer |
| Unread | `GET /api/v1/notifications/unread-count` | ഇല്ല | Bearer |
| Mark one | `PATCH /api/v1/notifications/{id}/read` | ഇല്ല | Bearer |
| Mark all | `PATCH /api/v1/notifications/read-all` | ഇല്ല | Bearer |

### Sample login body (വീണ്ടും)

```json
{
  "email": "student01@earnmate.test",
  "password": "Password@123"
}
```

### Sample success list shape

```json
{
  "success": true,
  "message": "Success",
  "data": {
    "totalCount": 2,
    "items": [
      {
        "id": 21,
        "title": "Test notification",
        "message": "SignalR delivery check for your account.",
        "type": "TestPush",
        "referenceId": null,
        "referenceType": null,
        "isRead": false,
        "readAt": null,
        "createdAt": "2026-11-11T10:26:13.6766789"
      }
    ]
  },
  "errors": []
}
```

---

## പാസ് / ഫെയിൽ ചെക്ക്‌ലിസ്റ്റ് (പ്രിന്റ് ചെയ്ത് ടിക്ക് ചെയ്യാം)

- [ ] B1 Create (`test-push`) → 200 + `id`  
- [ ] B2 GET സ്വന്തം ലിസ്റ്റിൽ `id` ഉണ്ട്; മറ്റേ യൂസറിൽ ഇല്ല  
- [ ] B3 മറ്റേ യൂസർ mark-read → **404**  
- [ ] B4 unread-count ശരി  
- [ ] B5 mark-read → `isRead: true`, count കുറയുന്നു  
- [ ] C2 ലോഗിൻ ശേഷം ബെൽ കാണുന്നു  
- [ ] C3 ഡ്രോപ്പ്‌ഡൗണിൽ ലിസ്റ്റ്  
- [ ] C4 live push (റിഫ്രഷ് ഇല്ലാതെ)  
- [ ] D offline-ൽ create → online-ൽ catch-up  
- [ ] E1 empty / E2 loading / E3 read-unread വ്യത്യാസം  

---

## പതിവ് പ്രശ്നങ്ങൾ (ട്രബിൾഷൂട്ട്)

| പ്രശ്നം | പരിശോധിക്കുക |
|---|---|
| 401 Unauthorized | Token കാലഹരണപ്പെട്ടോ? `Bearer ` സ്പേസ് ശരിയാണോ? |
| ബെൽ ഇല്ല | ലോഗിൻ ആയോ? Header ലോഡ് ആയോ? |
| Live push വരുന്നില്ല | API 5011-ലാണോ? `VITE_API_BASE_URL` ശരിയാണോ? CORS `localhost` vs `127.0.0.1`? |
| മറ്റേ യൂസറിന് test-push പോകുന്നില്ല | സാധാരണം — `test-push` self-only; workflow ഉപയോഗിക്കുക |
| Offline catch-up ഇല്ല | API ഓടുന്നുണ്ടോ? Online ആയ ശേഷം reconnect/invalidate കാത്തിരുന്നോ? |

---

## കൂടുതൽ വായന

- തുടക്കക്കാർക്ക് ആർക്കിടെക്ചർ സംഗ്രഹം: `NOTIFICATION_BEGINNER_GUIDE.md`  
- വിശദമായ ആർക്കിടെക്ചർ / ഇന്റർവ്യൂ: `NOTIFICATION_ARCHITECTURE.md`

---

*ഈ ഗൈഡ് ഡോക്കുമെന്റേഷൻ മാത്രമാണ് — ഇവിടെ ടെസ്റ്റുകൾ റൺ ചെയ്തതായി അവകാശപ്പെടുന്നില്ല. നിങ്ങൾ സ്വയം ഓരോ സ്റ്റെപ്പും ചെയ്ത് ചെക്ക്‌ലിസ്റ്റ് അപ്‌ഡേറ്റ് ചെയ്യുക.*
