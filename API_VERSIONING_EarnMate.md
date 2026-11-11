# EarnMate API Versioning — Technical Documentation

> Generated from the **actual** EarnMate codebase (ASP.NET Core 8).  
> Labels used below:  
> - **IMPLEMENTED** — present in source today  
> - **NOT IMPLEMENTED** — not found in source  
> - **RECOMMENDATION** — suggested improvement, not current behavior

---

# 1. Introduction

## What is API Versioning?

API Versioning lets the same product expose **more than one contract** for the same resource over time. Clients choose which contract they talk to (for example `/api/v1/...` vs `/api/v2/...`) so the backend can evolve without forcing every client to upgrade on the same day.

## Why do we need API Versioning?

Without versioning, changing a response shape (renaming a field, removing a property, changing meaning) can break mobile apps, web frontends, and partner integrations that still expect the old shape.

## Why did we implement it in EarnMate?

**IMPLEMENTED**

EarnMate already shipped many clients against literal paths such as `/api/v1/students/me` (see `Frontend/src/api/routs.ts`). The project needed:

1. A formal versioning system (not only the string `v1` in routes).
2. Room to introduce **V2** response contracts (extra fields) without breaking the React app.
3. Swagger documents per version for developers and interviews/demos.

## What problem does it solve for existing frontend clients?

**IMPLEMENTED — backward compatible URL strategy**

All frontend routes still call `/api/v1/...`. Controllers were migrated from hardcoded:

```csharp
[Route("api/v1/students")]
```

to:

```csharp
[Route("api/v{version:apiVersion}/students")]
[ApiVersion(1.0)]
```

With `SubstituteApiVersionInUrl = true`, version `1.0` is exposed in URLs as `v1`. So `GET /api/v1/students/me` continues to hit the same V1 action the React client already uses.

## Backward compatibility — EarnMate example

| Client | URL | Result |
|--------|-----|--------|
| Existing React student app | `GET /api/v1/students/me` | Returns `StudentProfileResponse` (original fields only) |
| New / experimental client | `GET /api/v2/students/me` | Returns `StudentProfileV2Response` (same fields + `isProfileComplete`) |

The old client does **not** need to understand `isProfileComplete`. That is backward compatibility in practice.

---

# 2. Technologies and Packages

**Source:** `Backend/EarnMate.Api/EarnMate.Api.csproj`

| Package | Version | Purpose in EarnMate |
|---------|---------|---------------------|
| `Asp.Versioning.Mvc` | 8.1.0 | MVC API versioning: `[ApiVersion]`, `[MapToApiVersion]`, version-aware action selection |
| `Asp.Versioning.Mvc.ApiExplorer` | 8.1.0 | Groups endpoints by version for OpenAPI/Swagger (`IApiVersionDescriptionProvider`, `DescribeApiVersions`) |
| `Asp.Versioning.Http` | 8.1.0 | HTTP versioning primitives (`ApiVersion`, readers such as `UrlSegmentApiVersionReader`) |
| `Swashbuckle.AspNetCore` | 6.6.2 | Generates OpenAPI documents and hosts Swagger UI |
| `Microsoft.AspNetCore.Authentication.JwtBearer` | 8.0.11 | JWT auth (separate from versioning; used by Swagger Authorize) |

**NOT IMPLEMENTED:** header-based or query-string versioning packages/readers beyond URL segment.

---

# 3. Project Architecture

## Where versioning lives

```
Backend/
  EarnMate.Api/
    Program.cs                          ← AddApiVersioning, Swagger UI version endpoints
    Swagger/
      ConfigureSwaggerOptions.cs        ← one OpenAPI doc per discovered version
    Controllers/
      StudentsController.cs             ← V1 + V2 demo (GET me)
      AuthController.cs                 ← V1 only
      EmployersController.cs            ← V1 only
      ShiftsController.cs               ← V1 only
      ShiftListController.cs            ← V1 only
      MasterDataController.cs           ← V1 only
      CandidateListController.cs        ← V1 only
      EmployerRosterController.cs       ← V1 only
      WeatherForecastController.cs      ← V1 marked Deprecated = true
  EarnMate.Application/
    Students/
      IStudentService.cs
      StudentService.cs                 ← GetMyProfileV2Async reuses GetMyProfileAsync
    Models/DTO/
      StudentProfileResponse.cs         ← V1 contract
      StudentProfileV2Response.cs       ← V2 contract (+ IsProfileComplete)
Frontend/
  src/api/routs.ts                      ← still calls /api/v1/... only
```

**Clean Architecture note (IMPLEMENTED):** Version attributes and routes stay in the **Api** layer. Application adds a thin V2 DTO/mapper; repositories are unchanged for V2 profile reads.

---

# 4. Program.cs Configuration

**Source:** `Backend/EarnMate.Api/Program.cs` (lines 67–83, 85–140)

```csharp
builder
    .Services.AddApiVersioning(options =>
    {
        options.DefaultApiVersion = new ApiVersion(1, 0);
        options.AssumeDefaultVersionWhenUnspecified = true;
        options.ReportApiVersions = true;
        options.ApiVersionReader = new UrlSegmentApiVersionReader();
    })
    .AddMvc()
    .AddApiExplorer(options =>
    {
        options.GroupNameFormat = "'v'VVV";
        options.SubstituteApiVersionInUrl = true;
    });
```

### `AddApiVersioning()`

| | |
|--|--|
| **Meaning** | Registers the API versioning services. |
| **Why** | Enables version metadata and readers for controllers. |
| **EarnMate** | Entry point for all URL versioning behavior. |

### `DefaultApiVersion = new ApiVersion(1, 0)`

| | |
|--|--|
| **Meaning** | Preferred version when none is specified. |
| **Why** | Aligns with the existing `/api/v1` frontend. |
| **EarnMate** | Default is **1.0**. |

### `AssumeDefaultVersionWhenUnspecified = true`

| | |
|--|--|
| **Meaning** | If no version can be read, assume the default. |
| **Why** | Soft landing for clients that omit a version. |
| **EarnMate practical note** | Almost every controller route **requires** `v{version:apiVersion}` in the path. A call like `/api/students/me` usually **fails routing** (404) before “unspecified version” logic helps. So this setting is configured, but most EarnMate URLs always carry an explicit version segment. |

### `ReportApiVersions = true`

| | |
|--|--|
| **Meaning** | Adds response headers describing supported / deprecated versions (e.g. `api-supported-versions`, `api-deprecated-versions`). |
| **Why** | Clients and operators can discover version status. |
| **EarnMate** | Enabled globally. |

### `ApiVersionReader = new UrlSegmentApiVersionReader()`

| | |
|--|--|
| **Meaning** | Read the version from a URL path segment constrained by `:apiVersion`. |
| **Why** | Matches EarnMate’s existing `/api/v1/...` style. |
| **EarnMate example** | In `/api/v2/students/me`, the reader resolves version **2.0**. |

**NOT IMPLEMENTED:** `HeaderApiVersionReader`, `QueryStringApiVersionReader`, or combined readers.

### `.AddMvc()`

| | |
|--|--|
| **Meaning** | Hooks versioning into MVC/controller action selection. |
| **Why** | Controllers use `[ApiVersion]` / `[MapToApiVersion]`. |
| **EarnMate** | Required for `StudentsController` V1/V2 action split. |

### `.AddApiExplorer(...)`

| | |
|--|--|
| **Meaning** | Makes API Explorer version-aware for Swagger. |
| **Why** | Separate OpenAPI docs per version. |

### `GroupNameFormat = "'v'VVV"`

| | |
|--|--|
| **Meaning** | Format for Swagger group names. `'v'` is literal; `VVV` is major + optional minor. |
| **EarnMate** | Groups become **`v1`**, **`v2`** (not `1.0`). |
| **Example** | Swagger JSON: `/swagger/v1/swagger.json`, `/swagger/v2/swagger.json`. |

### `SubstituteApiVersionInUrl = true`

| | |
|--|--|
| **Meaning** | Replaces `{version}` in route templates inside OpenAPI with the concrete group version. |
| **Why** | Swagger “Try it out” shows `/api/v1/students/me` instead of `/api/v{version}/students/me`. |
| **EarnMate** | Keeps docs aligned with real frontend URLs. |

### Related Swagger DI (IMPLEMENTED)

```csharp
builder.Services.AddTransient<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerOptions>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(... JWT Bearer security ...);
```

And in Development:

```csharp
app.UseSwagger();
app.UseSwaggerUI(options =>
{
    foreach (var description in app.DescribeApiVersions())
    {
        options.SwaggerEndpoint(
            $"/swagger/{description.GroupName}/swagger.json",
            $"EarnMate {description.GroupName.ToUpperInvariant()}"
        );
    }
});
```

---

# 5. URL Segment Versioning

**IMPLEMENTED example from EarnMate:**

```csharp
[Route("api/v{version:apiVersion}/students")]
```

### Breaking down the template

| Part | Meaning |
|------|---------|
| `api` | Literal path segment — EarnMate’s API root namespace. |
| `v` | Literal character before the version number (`v1`, `v2`). |
| `{version}` | Route parameter name that holds the version token from the URL. |
| `:apiVersion` | Route **constraint** from Asp.Versioning. Only values that parse as API versions match this route. |

### How the version is read

1. Request URL: `https://localhost:7207/api/v2/students/me`
2. Route matches template `api/v{version:apiVersion}/students` + `[HttpGet("me")]`
3. `UrlSegmentApiVersionReader` reads the `version` route value → API version **2.0**
4. Versioning middleware/MVC selects an action that supports 2.0 and is mapped to 2.0

### Does `{version}` bind to a C# action parameter automatically?

**Usually no — and EarnMate does not bind it.**

EarnMate actions look like:

```csharp
public async Task<IActionResult> Me(CancellationToken cancellationToken)
```

There is **no** `ApiVersion version` or `string version` parameter. The versioning system uses the route value **internally** for selection; it does not require a method argument.

### When would `[FromRoute]` be needed?

**RECOMMENDATION / rare case:** only if an action itself needs the version value in business logic, e.g.:

```csharp
public IActionResult Demo([FromRoute] string version) { ... }
```

or injecting `IApiVersioningFeature` / `HttpContext.GetRequestedApiVersion()`.  
**NOT IMPLEMENTED** in EarnMate controllers today.

### Other EarnMate route templates (IMPLEMENTED)

| Controller | Route |
|------------|-------|
| Auth | `api/v{version:apiVersion}/auth` |
| Employer profile | `api/v{version:apiVersion}/employer` |
| Candidates | `api/v{version:apiVersion}/employer/candidates` |
| Roster | `api/v{version:apiVersion}/employer/roster` |
| Shifts | `api/v{version:apiVersion}/shifts` |
| Shift list | `api/v{version:apiVersion}/shiftList` |
| Master data | `api/v{version:apiVersion}` (then `colleges`, `skills`, …) |
| Weather (deprecated demo) | `api/v{version:apiVersion}/weatherforecast` |

---

# 6. Controller and Action Versioning

## Attributes used in EarnMate

### `[ApiVersion]`

Declares which API version(s) a controller supports.

```csharp
// Most controllers — V1 only
[ApiVersion(1.0)]

// Students — V1 and V2
[ApiVersion(1.0)]
[ApiVersion(2.0)]

// WeatherForecast — V1 marked deprecated at attribute level
[ApiVersion(1.0, Deprecated = true)]
```

### `[MapToApiVersion]`

Pins a **specific action** to one version when the controller supports multiple versions.

**IMPLEMENTED — `StudentsController`:**

| Action | Attribute | URL | Response type |
|--------|-----------|-----|---------------|
| `Me` | `[MapToApiVersion(1.0)]` | `GET /api/v1/students/me` | `ApiResponse<StudentProfileResponse>` |
| `MeV2` | `[MapToApiVersion(2.0)]` | `GET /api/v2/students/me` | `ApiResponse<StudentProfileV2Response>` |
| `UpdateMe`, applications, QR, apply, accept | `[MapToApiVersion(1.0)]` | `/api/v1/students/...` only | existing V1 contracts |

### How version-specific actions are selected

For `GET /api/v2/students/me`:

1. Controller matches (`StudentsController` supports 2.0).
2. Among two `[HttpGet("me")]` actions, only `MeV2` is mapped to 2.0.
3. `Me` (V1) is ignored for this request.

### Shared actions across versions

**NOT IMPLEMENTED** as dual-mapped shared actions.  
Other student endpoints are explicitly **V1-only** via `[MapToApiVersion(1.0)]`.  
Calling `GET /api/v2/students/applications` is therefore an **unsupported version / no matching action** scenario for V2 (see §13).

### Controllers that are V1-only (IMPLEMENTED)

Auth, Employers, Shifts, ShiftList, MasterData, CandidateList, EmployerRoster — each has `[ApiVersion(1.0)]` only (no `[MapToApiVersion]` needed when there is a single version).

### Unsupported version

**IMPLEMENTED behavior (framework):** requesting a version the controller/action does not support typically returns **HTTP 400** with an API versioning error payload (Asp.Versioning), not EarnMate’s custom `ApiResponse<T>` wrapper.  
Exact status/body should be verified in Postman (see §14).

---

# 7. Complete Request Lifecycle

## Corrected EarnMate flow

```text
Frontend (React) builds URL from routs.ts
    e.g. GET /api/v1/students/me  (+ Authorization: Bearer …)
        ↓
ASP.NET Core endpoint routing matches
    Route template: api/v{version:apiVersion}/students + HttpGet("me")
        ↓
UrlSegmentApiVersionReader reads route value "version" → 1.0
        ↓
API Versioning checks controller/action compatibility
    StudentsController supports 1.0 and 2.0
    Me is MapToApiVersion(1.0) → selected
    MeV2 is skipped
        ↓
[Authorize(Roles = "Student")] runs (authentication/authorization — separate concern)
        ↓
Action calls IStudentService.GetMyProfileAsync
        ↓
ApiResponse<StudentProfileResponse> returned
(+ api-supported-versions headers because ReportApiVersions = true)
```

## Mermaid sequence diagram

```mermaid
sequenceDiagram
    participant FE as React Frontend
    participant RT as ASP.NET Routing
    participant VR as UrlSegmentApiVersionReader
    participant VS as API Version Selector
    participant CTL as StudentsController
    participant SVC as StudentService

    FE->>RT: GET /api/v2/students/me + JWT
    RT->>VR: Match api/v{version:apiVersion}/students/me
    VR->>VS: Requested version = 2.0
    VS->>CTL: Select MeV2 (MapToApiVersion 2.0)
    Note over CTL: Me (V1) not selected
    CTL->>CTL: Authorize Student role
    CTL->>SVC: GetMyProfileV2Async(userId)
    SVC->>SVC: GetMyProfileAsync then StudentProfileV2Response.From
    SVC-->>CTL: StudentProfileV2Response
    CTL-->>FE: 200 ApiResponse + isProfileComplete
```

---

# 8. Swagger and OpenAPI Integration

## Concepts

| Term | Meaning |
|------|---------|
| **OpenAPI** | The specification / document describing the API (JSON/YAML schemas, paths, security). |
| **Swagger** | Historically the name of the spec; today often means the tooling ecosystem. |
| **Swagger UI** | Browser UI that renders an OpenAPI document and lets you try endpoints. |

EarnMate uses **Swashbuckle** to generate OpenAPI from controllers and show Swagger UI.

## Why separate documents per version?

**IMPLEMENTED**

If V1 and V2 shared one Swagger doc, `GET /students/me` would collide or confuse consumers.  
`ConfigureSwaggerOptions` creates one `SwaggerDoc` per `ApiVersionDescription` (`v1`, `v2`). ApiExplorer includes **only endpoints that belong to that version** in each document.

## Actual URLs (from `launchSettings.json` https profile)

| Item | URL |
|------|-----|
| Swagger UI | `https://localhost:7207/swagger` (also `http://localhost:5011/swagger`) |
| V1 OpenAPI JSON | `https://localhost:7207/swagger/v1/swagger.json` |
| V2 OpenAPI JSON | `https://localhost:7207/swagger/v2/swagger.json` |

Swagger is registered **only when `IsDevelopment()`** is true.

**NOT IMPLEMENTED:** Swagger in Staging/Production environments.

---

# 9. ConfigureSwaggerOptions.cs Deep Dive

**Source:** `Backend/EarnMate.Api/Swagger/ConfigureSwaggerOptions.cs`

```csharp
public sealed class ConfigureSwaggerOptions : IConfigureOptions<SwaggerGenOptions>
{
    private readonly IApiVersionDescriptionProvider _provider;

    public ConfigureSwaggerOptions(IApiVersionDescriptionProvider provider)
    {
        _provider = provider;
    }

    public void Configure(SwaggerGenOptions options)
    {
        foreach (var description in _provider.ApiVersionDescriptions)
        {
            options.SwaggerDoc(description.GroupName, CreateInfo(description));
        }
    }

    private static OpenApiInfo CreateInfo(ApiVersionDescription description)
    {
        var info = new OpenApiInfo
        {
            Title = "EarnMate API",
            Version = description.ApiVersion.ToString(),
            Description =
                "EarnMate Web API. URL versioning: /api/v{version}/… "
                + "Existing clients keep using /api/v1/…",
        };

        if (description.IsDeprecated)
        {
            info.Description += " This API version has been deprecated and will be retired.";
        }

        return info;
    }
}
```

### Line-by-line

| Piece | Explanation |
|-------|-------------|
| `IConfigureOptions<SwaggerGenOptions>` | ASP.NET Options pattern: configure SwaggerGen after DI is ready. |
| Constructor injection of `IApiVersionDescriptionProvider` | Provides discovered versions (`v1`, `v2`) from ApiExplorer. |
| `Configure(...)` | Runs when SwaggerGen options are built. |
| `ApiVersionDescriptions` | Collection of version metadata (group name, version, deprecated flag). |
| `SwaggerDoc(groupName, info)` | Registers an OpenAPI document id (e.g. `v1`) with title/description. |
| `CreateInfo` | Builds `OpenApiInfo` for that document. |
| `IsDeprecated` | If the **version description** is deprecated, append retirement text. |

### Why separate from `Program.cs`?

**IMPLEMENTED design choice:** keeps `Program.cs` thinner and isolates Swagger document creation. It also needs `IApiVersionDescriptionProvider`, which is easier via DI in a dedicated options class than inline in `Program.cs`.

### Important EarnMate nuance about `IsDeprecated`

WeatherForecast uses `[ApiVersion(1.0, Deprecated = true)]`, but **most production controllers** declare non-deprecated `[ApiVersion(1.0)]`.  
Therefore the **whole `v1` Swagger document** may **not** show as deprecated (`description.IsDeprecated` often false for mixed metadata). Deprecation messaging on the **document** may not appear even though WeatherForecast is annotated deprecated.

**RECOMMENDATION:** treat WeatherForecast as a **local deprecation demo**, and verify in Swagger whether the operation/document shows deprecated. For real product deprecation, mark the version consistently or deprecate specific operations with clear sunset policy.

---

# 10. JWT Authentication Integration

**Do not confuse with versioning.** Version selects the contract; JWT proves who the caller is.

## What is configured (IMPLEMENTED in `Program.cs` SwaggerGen)

- Security definition name: **`Bearer`**
- Type: HTTP bearer scheme, JWT format
- Description: *"Paste the login token only. Do not type Bearer."*
- Global security requirement attached to generated docs

## How to call a protected API from Swagger UI

1. Login via `POST /api/v1/auth/login` (V1 document) with student/employer credentials.
2. Copy the access token from the response.
3. Click **Authorize** in Swagger UI.
4. Paste **token only** (no `Bearer ` prefix — Swashbuckle adds the scheme).
5. Call `GET /api/v1/students/me` or switch document to V2 and call `GET /api/v2/students/me`.

Versioning still applies to the URL; authorization still requires a valid Student JWT for those endpoints.

---

# 11. Practical API Examples

## V1 — student profile (IMPLEMENTED)

```http
GET https://localhost:7207/api/v1/students/me
Authorization: Bearer <student-access-token>
```

Response shape (fields from `StudentProfileResponse`, wrapped in `ApiResponse<T>`):

- `fullName`, `email`, `phone`
- `collegeId`, `collegeName`
- `courseId`, `courseName`
- `semesterId`, `semesterName`

**No `isProfileComplete` field in V1.**

Frontend already uses this URL:

```ts
students: { me: '/api/v1/students/me', ... }
```

## V2 — student profile (IMPLEMENTED)

```http
GET https://localhost:7207/api/v2/students/me
Authorization: Bearer <student-access-token>
```

Same base fields as V1 **plus**:

- `isProfileComplete` (bool) — computed in `StudentProfileV2Response.From(...)`

Service path (no duplicated DB logic):

```csharp
public async Task<StudentProfileV2Response?> GetMyProfileV2Async(...)
{
    var profile = await GetMyProfileAsync(userId, cancellationToken);
    return profile is null ? null : StudentProfileV2Response.From(profile);
}
```

## Compare V1 vs V2 (IMPLEMENTED)

| | V1 | V2 |
|--|----|----|
| URL | `/api/v1/students/me` | `/api/v2/students/me` |
| Action | `Me` | `MeV2` |
| DTO | `StudentProfileResponse` | `StudentProfileV2Response` |
| Extra field | none | `isProfileComplete` |
| Used by React today | **Yes** | **No** |

## Swagger UI / JSON (IMPLEMENTED in Development)

- UI: `/swagger`
- Docs: `/swagger/v1/swagger.json`, `/swagger/v2/swagger.json`
- UI labels: `EarnMate V1`, `EarnMate V2`

## Unsupported version examples

| Request | Expected class of result |
|---------|--------------------------|
| `GET /api/v3/students/me` | Unsupported API version (framework error) |
| `GET /api/v2/students/applications` | No V2 mapping for that action (unsupported / not found style failure) |
| `GET /api/students/me` | Route mismatch (no `{version}` segment) → typically 404 |

## Deprecated demo endpoint (IMPLEMENTED)

```http
GET https://localhost:7207/api/v1/weatherforecast
```

- Controller: `WeatherForecastController`
- `[ApiVersion(1.0, Deprecated = true)]`
- Still callable; logs a warning when hit
- Not used by EarnMate frontend

---

# 12. Backward Compatibility and Future Versioning

## Already implemented in EarnMate

1. Existing React app continues on **V1** URLs only (`routs.ts`).
2. Backend supports **V2** for `GET students/me` with an additive field.
3. V2 mapping reuses V1 service logic.
4. Default API version is **1.0**.
5. WeatherForecast shows how to mark a version/controller deprecated at attribute level.

## Realistic future lifecycle (RECOMMENDATION — not fully automated today)

1. Keep V1 stable while mobile/web catch up.
2. Move new UI features to V2 (or V3 later).
3. Announce deprecation (`Deprecated = true`, headers, docs, sunset date).
4. Monitor traffic on V1.
5. Retire V1 routes after clients migrate.

**NOT IMPLEMENTED:** automated sunset dates, feature flags per version, or removing V1 from production.

---

# 13. Error Handling and Edge Cases

| Scenario | What EarnMate source shows | Needs testing? |
|----------|----------------------------|----------------|
| Missing version (`/api/students/me`) | Routes require `{version:apiVersion}` → likely **404** | Yes |
| Invalid version format (`/api/vabc/students/me`) | Constraint should reject match → **404** or version error | Yes |
| Unsupported version (`/api/v9/students/me`) | Asp.Versioning error (commonly **400**) | Yes |
| Deprecated WeatherForecast | Still **200** with forecast payload; warning logged | Yes — confirm headers |
| Whole V1 marked deprecated in Swagger | Unlikely while production controllers keep non-deprecated 1.0 | Yes |
| Swagger outside Development | **NOT IMPLEMENTED** (UI/JSON unavailable) | N/A |
| Swagger doc not found (`/swagger/v9/swagger.json`) | Typical **404** from Swashbuckle | Yes |

**NOT IMPLEMENTED:** custom EarnMate `ApiResponse` wrapper specifically for versioning failures.

---

# 14. Testing API Versioning

## Positive cases

| # | Request | Verify |
|---|---------|--------|
| 1 | `POST /api/v1/auth/login` | Token issued (unchanged V1 auth) |
| 2 | `GET /api/v1/students/me` + Student JWT | 200; **no** `isProfileComplete` |
| 3 | `GET /api/v2/students/me` + Student JWT | 200; **has** `isProfileComplete` |
| 4 | Open `/swagger` | Dropdown shows EarnMate V1 and V2 |
| 5 | Open V2 doc | Primarily / mainly `GET /students/me` for students surface |
| 6 | `GET /api/v1/employer/roster` + Employer JWT | Still works (V1-only controller) |
| 7 | Response headers on versioned call | Look for `api-supported-versions` |

## Negative cases

| # | Request | Verify |
|---|---------|--------|
| 1 | `GET /api/v2/students/applications` | Fails (not mapped to V2) |
| 2 | `GET /api/v3/students/me` | Unsupported version |
| 3 | `GET /api/v1/students/me` without JWT | 401/403 (auth, not versioning) |
| 4 | `GET /api/v1/weatherforecast` | Succeeds but treated as deprecated demo |
| 5 | Employer JWT on `/api/v2/students/me` | 403 role failure (authz) |

### Postman tips

- Duplicate the V1 `me` request and only change `v1` → `v2` in the path.
- Compare JSON keys side by side.
- Inspect Headers tab for version reporting.

---

# 15. Interview Preparation

## Beginner

**Q: What is API Versioning?**  
A: Serving multiple API contracts so clients can upgrade on their own schedule.

**Q: How does EarnMate expose versions?**  
A: URL segment, e.g. `/api/v1/students/me` and `/api/v2/students/me`.

**Q: Does the React app use V2 today?**  
A: No. `routs.ts` still points at `/api/v1/...`.

## Intermediate

**Q: Why URL segment versioning instead of headers?**  
A: EarnMate already used `/api/v1` paths; URL versioning stays visible, cache-friendly, and matches Swagger “Try it out” without custom headers.

**Q: What is `ApiVersionReader` in EarnMate?**  
A: `UrlSegmentApiVersionReader` — reads version from `{version:apiVersion}` in the route.

**Q: What is `IApiVersionDescriptionProvider`?**  
A: Service that lists discovered API versions for Swagger document generation (`v1`, `v2`).

**Q: How does Swagger support multiple versions here?**  
A: `ConfigureSwaggerOptions` calls `SwaggerDoc` per description; Swagger UI registers one endpoint per `DescribeApiVersions()` group.

**Q: How do you add V2 without breaking V1?**  
A: Keep V1 action/`StudentProfileResponse`; add V2 action/`StudentProfileV2Response` with additive field; reuse `GetMyProfileAsync`.

## Senior

**Q: Difference between API Versioning and OpenAPI?**  
A: Versioning is runtime contract selection. OpenAPI is documentation/metadata of those contracts. EarnMate uses Asp.Versioning for selection and Swashbuckle for OpenAPI/Swagger UI.

**Q: How does versioning interact with JWT?**  
A: Independently. Version picks the action; `[Authorize]` still validates the token/role afterward.

**Q: What happens on unsupported version?**  
A: Asp.Versioning rejects before/at action selection (commonly 400). Not EarnMate’s business `ApiResponse` path.

**Q: How would you deprecate V1 in production?**  
A: Mark version/operations deprecated, report headers, document sunset, monitor usage, then remove V1 actions after clients move — WeatherForecast is only a small demo today.

**Q: Any design smell in current V2 surface?**  
A: Only `GET me` is V2; other student routes remain V1-only. That is fine for a demo, but a product V2 should be a coherent resource set, not one orphan endpoint.

---

# 16. Senior Developer Best Practices

| Topic | Guidance |
|-------|----------|
| When to add a version | Breaking change to request/response semantics that old clients cannot ignore |
| When **not** to | Additive optional fields many clients can ignore; pure bugfixes; internal refactors |
| Backward-compatible | New optional properties, new endpoints, looser validation |
| Breaking | Rename/remove fields, change types/meaning, require new mandatory fields |
| Lifecycle | Introduce → advertise → deprecate → sunset → remove |
| Microservices | Version at the public edge; avoid forcing every internal service to share the same URL version scheme blindly |
| Contract stability | Prefer expanding V2 carefully; don’t churn V2 weekly |

---

# 17. Current Implementation Review

## What is implemented correctly

- Formal Asp.Versioning packages for .NET 8  
- URL segment strategy aligned with existing frontend  
- Default version 1.0 + report versions  
- Swagger multi-doc + UI version selector  
- Real V1/V2 split on `StudentsController.GET me`  
- V2 DTO mapped from V1 service (no duplicated data access)  
- Auth/JWT left intact  
- Controllers remain thin  

## What is missing / weak

| Item | Status |
|------|--------|
| Frontend consumption of V2 | **NOT IMPLEMENTED** |
| Broad V2 API surface | **NOT IMPLEMENTED** (only profile GET) |
| Query/header versioning | **NOT IMPLEMENTED** |
| Custom version-error `ApiResponse` | **NOT IMPLEMENTED** |
| Production Swagger | **NOT IMPLEMENTED** (Dev only) |
| Clear product sunset policy for V1 | **NOT IMPLEMENTED** |
| Automated tests for version selection | **NOT IMPLEMENTED** (not found in inspection) |

## Potential Issues and Improvements

1. **Deprecation signal dilution:** WeatherForecast marks `1.0` deprecated locally while core APIs still advertise active `1.0` — document-level deprecation text may never appear.  
2. **Partial V2:** `/api/v2/students/applications` etc. are easy foot-guns.  
3. **`AssumeDefaultVersionWhenUnspecified`:** limited effect because routes require a version segment.  
4. **Security:** Versioning does not replace authz; ensure every new V2 action keeps `[Authorize]` (StudentsController still has class-level Student role — good).  
5. **Production readiness:** Good foundation for demos and gradual evolution; before calling it “fully production versioned,” add tests, a coherent V2 surface or explicitly document V2 as preview, and a deprecation runbook.

## Recommended next steps (RECOMMENDATION)

- Add integration tests for V1 vs V2 `me`.  
- Decide whether V2 is preview-only; if yes, document that in Swagger `OpenApiInfo`.  
- When ready to deprecate a real product version, deprecate consistently and communicate sunset dates.  
- Only then update frontend `routs.ts` for selected V2 calls.

---

# 18. Final Summary

## Implementation summary

EarnMate uses **URL-segment API versioning** (`Asp.Versioning.*` 8.1.0) with default **v1**, Swagger documents **`v1`/`v2`**, and a concrete V1/V2 demo on **`GET /students/me`**. The React app remains on **v1**, so existing clients stay compatible.

## Important classes and attributes

| Symbol | Role |
|--------|------|
| `Program.cs` | `AddApiVersioning`, ApiExplorer, Swagger UI endpoints |
| `ConfigureSwaggerOptions` | One OpenAPI doc per version |
| `[ApiVersion]` | Controller-supported versions |
| `[MapToApiVersion]` | Action-to-version mapping |
| `UrlSegmentApiVersionReader` | Reads version from URL |
| `StudentProfileResponse` / `StudentProfileV2Response` | V1 / V2 contracts |
| `StudentService.GetMyProfileV2Async` | V2 without duplicating queries |

## Request flow (short)

URL version segment → reader → compatible action (`MapToApiVersion`) → authorize → service → versioned response DTO.

## Important settings

- DefaultApiVersion = 1.0  
- ReportApiVersions = true  
- GroupNameFormat = `'v'VVV`  
- SubstituteApiVersionInUrl = true  
- Reader = URL segment only  

## Five key interview points

1. EarnMate versions by **URL** to preserve `/api/v1` clients.  
2. **V1 and V2** coexist on `StudentsController`; only `GET me` is dual-versioned.  
3. V2 adds **`isProfileComplete`** via mapping, not a second database pipeline.  
4. Swagger exposes **separate docs** (`/swagger/v1|v2/swagger.json`) with a UI selector.  
5. Versioning ≠ authentication: JWT still gates protected actions after the version is chosen.

---

*End of document — verified against EarnMate source files listed in §3.*
