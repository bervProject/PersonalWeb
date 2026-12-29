# Design Document

## Overview

This design resets the PersonalWeb repository into a Supabase-backed monorepo with three deliverables:

1. `web/`: the existing Vue 3 + Bulma static site (from `my-personal-web`), switched from Back4App to Supabase and still published to GitHub Pages.
2. `admin/PersonalWeb.Admin`: a new Blazor Web App (Interactive Server) with MudBlazor styling. It is the only component that holds Supabase privileged credentials, so the browser never sees the database connection.
3. `tools/PersonalWeb.Migrator`: a one-time .NET console tool that copies Back4App data (Announcement, Blog, Certification, Contact, Education, Experience, Research) into Supabase.

Supabase (PostgreSQL, PostgREST, Auth) is the only data store. The old .NET API, OData layer, EF Core migrations, Aspire projects, React admin, and test projects are deleted, and git history restarts with one commit.

### Key Decisions

| Decision | Choice | Rationale |
|---|---|---|
| Admin rendering | Blazor Interactive Server | UI logic and the service-role key stay on the server. WebAssembly would ship code to the browser and would need a separate backend-for-frontend to hide the key. |
| Admin hosting | Docker image on AWS Elastic Beanstalk (Docker on AL2023) | An Application Load Balancer supports WebSockets, which SignalR needs. Secrets come from Beanstalk environment properties. |
| Admin auth | Supabase Auth password grant, called server-side, then an ASP.NET Core cookie session | Supabase manages users and passwords. The browser only receives an HttpOnly cookie. |
| Admin authorization | Policy `AdminOnly`: user has `app_metadata.role = admin` or email is in `Admin:AllowedEmails` | Any account that could sign up in Supabase is not automatically an admin. |
| Admin data access | `Supabase` C# client (`supabase-csharp`) with service-role key, wrapped by `IContentRepository<T>` | The wrapper isolates the SDK, so UI and tests use an in-memory fake. |
| UI library | MudBlazor | First-party Blazor components with Material styling. Bulma has no maintained Blazor component set. |
| Public site data | `@supabase/supabase-js` with anon key, protected by Row Level Security | The anon key is public by design. RLS gives public read and no public write. |
| Migration | Console tool, schema dump first, idempotent upsert keyed on `legacy_object_id` | Re-running never duplicates rows. Dry-run mode shows counts without writing. |
| History reset | Delete `.git`, `git init`, one commit | Requested by the user. A force push to `origin` is left to the user. |

## Architecture

```mermaid
flowchart LR
    subgraph Browser
        V[Visitor]
        A[Admin user]
    end
    subgraph GitHubPages[GitHub Pages]
        W[web: Vue static site]
    end
    subgraph Beanstalk[AWS Elastic Beanstalk]
        ADM[PersonalWeb.Admin: Blazor Server]
    end
    subgraph Supabase
        PG[(PostgreSQL + RLS)]
        REST[PostgREST]
        AUTH[Supabase Auth]
    end
    B4A[(Back4App Parse)]
    MIG[PersonalWeb.Migrator]

    V --> W
    W -- anon key, SELECT only --> REST
    A -- cookie session over HTTPS/SignalR --> ADM
    ADM -- service-role key --> REST
    ADM -- password grant --> AUTH
    REST --> PG
    MIG -- REST API read --> B4A
    MIG -- service-role key, upsert --> REST
```

### Repository Layout

```text
/
├── .github/workflows/        web.yml, admin.yml, dependabot.yml
├── admin/
│   ├── PersonalWeb.Admin/            Blazor Web App (Interactive Server)
│   └── PersonalWeb.Admin.Tests/      xUnit + bUnit + FsCheck
├── src/
│   └── PersonalWeb.Data/             models, validators, repository abstractions, Supabase implementation
├── tools/
│   ├── PersonalWeb.Migrator/         one-time Back4App → Supabase console tool
│   └── PersonalWeb.Migrator.Tests/   xUnit + FsCheck
├── supabase/
│   ├── config.toml
│   └── migrations/                   versioned SQL (tables, RLS)
├── web/                              Vue 3 static site (moved from my-personal-web, no history)
├── PersonalWeb.slnx
├── README.md
└── LICENSE
```

Deleted: `PersonalWeb.Api`, `PersonalWeb.Api.Test`, `PersonalWeb.Api.Integration.Test`, `PersonalWeb.AppHost`, `PersonalWeb.MigrationService`, `PersonalWeb.ServiceDefaults`, the React `PersonalWeb.Admin`, root `docker-compose.yml`, `admin-vite-migration-plan.md`, `docs/portfolio-cms-plan.md`, `.bob/`, and the old workflows. `docs/Portfolio_CMS_SRS_v3.docx` is kept as reference unless the user says otherwise. `LICENSE` is kept.

### Trust Boundaries

```mermaid
flowchart TB
    subgraph Public[Public zone]
        W2[web + anon key]
    end
    subgraph Private[Private zone: server only]
        ADM2[Admin server process]
        ENV[(Environment variables / Beanstalk properties)]
        MIG2[Migrator on developer machine]
    end
    W2 -->|RLS: select only| DB[(Supabase)]
    ENV --> ADM2
    ADM2 -->|service-role| DB
    MIG2 -->|service-role from user-secrets/env| DB
```

The service-role key exists only in the admin server environment and in the developer's user-secrets for the migrator. It is never bound into a Blazor component parameter, never serialized to the circuit's client, and never written to logs.

## Components and Interfaces

### 1. Supabase Schema (`supabase/migrations`)

Each migration is a timestamped SQL file. Conventions for all seven tables:

- `id uuid primary key default gen_random_uuid()`
- `legacy_object_id text unique` (Parse `objectId`, null for rows created in the admin)
- `created_at timestamptz not null default now()`, `updated_at timestamptz not null default now()` with a shared `set_updated_at()` trigger
- `alter table ... enable row level security`
- Policy `public_read` for role `anon` and `authenticated`: `for select using (true)`
- No insert/update/delete policies, so only the service-role key (which bypasses RLS) can write

### 2. `PersonalWeb.Data` (class library)

```csharp
namespace PersonalWeb.Data.Repositories;

public interface IContentRepository<T> where T : ContentModel
{
    Task<IReadOnlyList<T>> ListAsync(CancellationToken ct = default);
    Task<T?> GetAsync(Guid id, CancellationToken ct = default);
    Task<T> CreateAsync(T item, CancellationToken ct = default);
    Task<T> UpdateAsync(T item, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}

public interface IContentUpserter<T> where T : ContentModel
{
    // Insert or update by LegacyObjectId. Used by the migrator.
    Task UpsertByLegacyIdAsync(T item, CancellationToken ct = default);
}
```

- `SupabaseContentRepository<T>` implements both interfaces over `Supabase.Client` (PostgREST). It maps `PostgrestException` to `ContentStoreException` with a safe message.
- `InMemoryContentRepository<T>` implements both interfaces for tests.
- Validators use `FluentValidation` (`AbstractValidator<T>`), one per model. A shared `UrlRules.IsHttpUrl(string?)` helper enforces absolute `http`/`https` URLs.
- `HtmlSanitizerService` wraps `HtmlSanitizer` (Ganss) and is used for `Announcement.Main`.

### 3. `PersonalWeb.Admin` (Blazor Web App)

Program wiring (shape, not full code):

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<SupabaseOptions>()
    .Bind(builder.Configuration.GetSection("Supabase"))
    .Validate(o => !string.IsNullOrWhiteSpace(o.Url), "Supabase:Url is required")
    .Validate(o => !string.IsNullOrWhiteSpace(o.ServiceRoleKey), "Supabase:ServiceRoleKey is required")
    .Validate(o => !string.IsNullOrWhiteSpace(o.AnonKey), "Supabase:AnonKey is required")
    .ValidateOnStart();

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddMudServices();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o => { o.Cookie.HttpOnly = true; o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                      o.Cookie.SameSite = SameSiteMode.Lax; o.LoginPath = "/login"; });
builder.Services.AddAuthorization(o => o.AddPolicy("AdminOnly", p => p.AddRequirements(new AdminRequirement())));
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddSingleton<IAuthorizationHandler, AdminRequirementHandler>();
builder.Services.AddSupabaseData();                // registers Supabase client + IContentRepository<T> for all models
builder.Services.AddHealthChecks();

var app = builder.Build();
app.UseForwardedHeaders();                          // Beanstalk ALB terminates TLS
app.UseAuthentication(); app.UseAuthorization(); app.UseAntiforgery();
app.MapHealthChecks("/healthz").AllowAnonymous();
app.MapPost("/auth/login", AuthEndpoints.LoginAsync).AllowAnonymous().DisableAntiforgery(); // form post, see below
app.MapPost("/auth/logout", AuthEndpoints.LogoutAsync).RequireAuthorization();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode().RequireAuthorization("AdminOnly");
```

Component list:

| Component | Responsibility |
|---|---|
| `Login.razor` (static SSR) | Email/password form posting to `/auth/login`. Cookie sign-in needs an `HttpContext`, which is not available in an interactive circuit, so this page is a static form and the minimal API signs in. |
| `MainLayout.razor` | `MudLayout` with `MudAppBar`, responsive `MudDrawer` listing seven sections, theme toggle, sign-out. |
| `Pages/{Entity}/Index.razor` | `MudDataGrid` list with search, sort, loading and empty states, edit and delete actions. |
| `Pages/{Entity}/Edit.razor` | `MudForm` bound to the model, validated by FluentValidation, used for create and edit. |
| `Shared/ConfirmDialog.razor` | Delete confirmation via `IDialogService`. |
| `Shared/ErrorBanner.razor` | Generic error message surface. |
| `AuthEndpoints` | Calls Supabase Auth, builds `ClaimsPrincipal`, signs in the cookie. |
| `AdminRequirementHandler` | Implements the authorization rule (see Property 2). |

`AuthEndpoints.LoginAsync` flow:

1. Read `email` and `password` from the form.
2. POST `{SupabaseUrl}/auth/v1/token?grant_type=password` with the anon key. This uses `HttpClient` server-side. The anon key is enough here.
3. On non-success: redirect to `/login?error=1` without session.
4. On success: parse `user.id`, `user.email`, `user.app_metadata.role`. Build claims `sub`, `email`, and `role` (when present). The Supabase access token is not stored in the cookie.
5. `HttpContext.SignInAsync(...)` with a sliding 8 hour expiry, then redirect to `/`.

`AdminRequirementHandler` succeeds when `IsAdmin(email, roleClaim, allowedEmails)` is true; otherwise the request returns 403 via `/access-denied`.

Pages (seven entity sets) and their fields (see Data Models).

### 4. `PersonalWeb.Migrator` (console)

Command line:

```text
PersonalWeb.Migrator schema  [--out back4app-schema.json]
PersonalWeb.Migrator migrate [--dry-run] [--classes Blog,Contact,...] [--batch-size 100]
```

Configuration (user-secrets or environment variables, never committed): `Back4App:ApplicationId`, `Back4App:RestApiKey`, `Back4App:BaseUrl` (default `https://parseapi.back4app.com`), `Supabase:Url`, `Supabase:ServiceRoleKey`.

Internal interfaces:

```csharp
public interface IParseClient
{
    Task<JsonDocument> GetSchemasAsync(CancellationToken ct);
    Task<IReadOnlyList<JsonElement>> GetPageAsync(string className, int skip, int limit, CancellationToken ct);
}

public static class ParseFetcher
{
    // Pages with skip/limit until a page returns fewer than `limit` items.
    public static Task<IReadOnlyList<JsonElement>> FetchAllAsync(IParseClient c, string cls, int pageSize, CancellationToken ct);
}

public interface IRecordMapper<T> where T : ContentModel
{
    T Map(JsonElement parseRecord);   // pure, deterministic
}

public static class ParseDate
{
    public static DateTimeOffset? Normalize(JsonElement? value);  // accepts {"__type":"Date","iso":"..."} or "2020-01-01T00:00:00.000Z" or null
}

public sealed record MigrationReport(string Class, int Fetched, int Written, int Failed, IReadOnlyList<string> Errors);

public sealed class MigrationRunner
{
    Task<IReadOnlyList<MigrationReport>> RunAsync(IEnumerable<string> classes, bool dryRun, CancellationToken ct);
}
```

Run order: `schema` is run first by the user to confirm field names (the mappers below are inferred from the Vue site's usage and are confirmed against the dump). `migrate` fetches each class fully, maps every record, and upserts through `IContentUpserter<T>` unless `--dry-run`. A failing record is recorded in `Errors` and the run continues. The process exits with code 1 if any record failed.

The Back4App keys currently committed in `my-personal-web/src/services/index.ts` must not be copied. After the migration, the user should rotate or delete them in Back4App.

### 5. `web/` (Vue static site)

- `src/services/index.ts` is replaced by `src/services/supabase.ts` exporting a `createClient(import.meta.env.VITE_SUPABASE_URL, import.meta.env.VITE_SUPABASE_ANON_KEY)` instance.
- A thin `src/services/content.ts` exposes `getAnnouncements()`, `getBlogs()`, `getCertifications()`, `getContacts()`, `getEducations()`, `getExperiences()`, `getResearches()`. Each returns rows already shaped for the existing views (camelCase aliases via `select('startDate:start_date, ...')`) so templates change minimally.
- Ordering moves into queries: experiences and educations `order('start_date', { ascending: false })`; certifications `order('expiration', { ascending: false, nullsFirst: false }).order('achieved_date', { ascending: false })`.
- Each page keeps `Promise.allSettled`, so one failing dataset does not blank the page.
- `.env.example` documents `VITE_SUPABASE_URL` and `VITE_SUPABASE_ANON_KEY`. CI injects them from GitHub Actions variables (not secrets, because the anon key is public).
- The Dockerfile, nginx config, CircleCI, `.do`, `.gitpod.yml` and the Docker workflow are removed, since hosting is GitHub Pages only. Cypress E2E tests are kept only if they still pass without Back4App; otherwise they are mocked at the network layer.

### 6. CI/CD

| Workflow | Trigger | Steps |
|---|---|---|
| `web.yml` | PR, push to `main` (paths `web/**`) | `yarn install --immutable`, lint, unit tests, build with `VITE_SUPABASE_*` variables; on push to `main` deploy `web/dist` to `gh-pages` with `peaceiris/actions-gh-pages` (`force_orphan: true`, as today) |
| `admin.yml` | PR, push to `main` (paths `admin/**`, `src/**`, `tools/**`, `PersonalWeb.slnx`) | `dotnet restore`, `dotnet build`, `dotnet test` with coverage |
| `codeql-analysis.yml` | PR, push, schedule | JavaScript/TypeScript and C# |
| `dependabot.yml` | weekly | `npm` in `/web`, `nuget` in `/`, `github-actions` in `/` |

Deployment of the admin to Beanstalk is documented in the README (build image, push to ECR or use `eb deploy` with `Dockerrun`), not automated in this reset.

### 7. Admin Dockerfile and Beanstalk notes

- Multi-stage `mcr.microsoft.com/dotnet/sdk:10.0` build and `aspnet:10.0` runtime image. It listens on port `8080` (`ASPNETCORE_URLS=http://+:8080`) and runs as a non-root user.
- Beanstalk environment properties map to configuration through double-underscore names: `Supabase__Url`, `Supabase__AnonKey`, `Supabase__ServiceRoleKey`, `Admin__AllowedEmails__0`.
- The ALB health check path is `/healthz`. Target group stickiness is enabled so a SignalR circuit stays on one instance, and the idle timeout is raised above the default 60 seconds.
- Data Protection keys must be shared if more than one instance runs. Initial deployment uses a single instance. Scaling out needs a shared key store (for example S3 or SSM) and is outside this reset.

## Data Models

All models derive from `ContentModel` (`Id`, `LegacyObjectId`, `CreatedAt`, `UpdatedAt`) and map to snake_case columns through `[Table]`/`[Column]` attributes from `Postgrest.Attributes`.

Field lists below are inferred from how `my-personal-web` reads each Parse class. The `schema` command output is the source of truth; any extra Parse field found there is added to both the model and the SQL migration before the admin pages are built.

| Table | Columns (besides common) | Parse source fields |
|---|---|---|
| `announcements` | `main text not null` (HTML) | `main` |
| `blogs` | `title text not null`, `link text not null`, `description text`, `icon text` | `title`, `link`, `description`, icon field if present |
| `certifications` | `name text not null`, `achieved_date timestamptz`, `expiration timestamptz`, `link text` | `Name`, `AchievedDate`, `Expiration`, `Link` |
| `contacts` | `title text not null`, `address text not null`, `icon text` | `title`, `address` |
| `educations` | `degree text not null`, `institution text`, `location text`, `date_label text`, `description text`, `department_link text`, `start_date timestamptz` | `degree`, `location`, `date`, `description`, `departmentLink`, `startDate` |
| `experiences` | `job text not null`, `department text not null`, `department_link text`, `description text`, `start_date timestamptz not null`, `end_date timestamptz` | `job`, `department`, `departmentLink`, `description`, `startDate`, `endDate` |
| `researches` | `title text not null`, `abstract_url text`, `paper_url text`, `published_label text` | `title`, `abstract`, `paper`, `publishData` |

Notes:

- Parse `Date` values arrive as `{"__type":"Date","iso":"..."}` for Certification and may be plain ISO strings elsewhere. `ParseDate.Normalize` handles both and stores UTC.
- Links are validated as absolute `http`/`https` URLs in the admin. Existing data that fails validation is still migrated and flagged in the migration report as a warning.
- `AdminOptions { string[] AllowedEmails }` and `SupabaseOptions { Url, AnonKey, ServiceRoleKey }` are the only configuration types.

## Error Handling

| Situation | Behavior |
|---|---|
| Missing `Supabase:*` configuration | `ValidateOnStart` fails the host start with a message naming the missing key. The value is never printed. |
| Supabase Auth rejects credentials | Redirect to `/login?error=1`, generic text "Invalid email or password", no cookie issued. |
| Supabase Auth unreachable | Same generic page message; details logged server-side without the credentials. |
| Authenticated but not an admin | 403 at `/access-denied`. |
| Validation failure on save | Field-level messages in `MudForm`; no repository call is made. |
| PostgREST error on list/save/delete | `ContentStoreException` caught in the page, `ErrorBanner` shows "Something went wrong. Try again.", full exception logged server-side. |
| Unhandled circuit exception | Blazor error UI; logged. Detailed errors are off in production (`DetailedErrors=false`). |
| Migrator: record mapping or upsert failure | Recorded in the class report, run continues, exit code 1 at the end. |
| Migrator: Back4App HTTP error | Retried up to three times with backoff, then the class is marked failed. Other classes continue. |
| Web: a dataset request fails | Error logged to console, the section renders empty, other sections render. |

## Testing Strategy

Dual approach: property-based tests for pure logic with large input spaces, example/integration/smoke tests for everything else.

- **Property-based tests** use FsCheck with the xUnit integration (`FsCheck.Xunit`), `MaxTest = 100` or higher. Each test carries the tag `Feature: supabase-reset, Property N: <title>`.
- **Unit and component tests**: xUnit and bUnit (Blazor components with `MudBlazor` services registered and a fake `IContentRepository<T>`), Vitest and `@vue/test-utils` for the web with a mocked Supabase client.
- **Integration tests**: `WebApplicationFactory<Program>` for the admin with a fake Supabase Auth `HttpMessageHandler` and in-memory repositories (login, redirects, 403, health, config validation). RLS tests run SQL against a local Supabase or plain Postgres container in CI using the migration files and the `anon` role.
- **Smoke tests**: a CI step asserts the removed projects are absent, no `parseapi.back4app.com` or `X-Parse-` strings exist outside the migrator, and `dotnet build PersonalWeb.slnx` succeeds.
- **UI rendering** (layout, drawer, theme, loading state) is checked with bUnit assertions for the existence of key elements and a manual visual review, not property tests.
- **Configuration and workflow files** (Dockerfile, workflows, dependabot) are verified by smoke checks and one manual deployment dry run.

### Requirement Coverage

| Requirement | Verified by |
|---|---|
| 1 Repository reset and layout | Smoke checks, manual `git log` review |
| 2 Static website on Supabase | Vitest examples, smoke grep, workflow review |
| 3 Supabase schema and RLS | SQL integration tests against the `anon` role |
| 4 Admin hosting and secret isolation | Properties 1, integration tests, config examples |
| 5 Admin authentication | Property 2, integration tests |
| 6 Admin content management | Properties 3 and 4, bUnit examples |
| 7 Admin styling | bUnit assertions, manual visual review |
| 8 Migrator | Properties 5 to 9, example tests |
| 9 CI/CD | Workflow smoke checks |
| 10 Documentation | Manual review |

## Correctness Properties

*A property is a characteristic that must hold for every valid execution of the system. Properties connect the requirements to automated checks.*

### Property 1: Service-role key is never sent to the browser

*For any* request path and method sent to the admin application (authenticated or not), neither the response headers nor the response body contain the configured service-role key.

**Validates: Requirements 4.3**

### Property 2: Admin authorization is exactly the allow-list or admin role

*For any* authenticated identity (email, optional role claim) and any allow-list of emails, the `AdminOnly` policy grants access if and only if the role claim equals `admin` or the email matches an allow-list entry (case-insensitive). Every other identity is denied.

**Validates: Requirements 5.4**

### Property 3: Validation accepts exactly the valid models

*For any* generated model of any of the seven entity types, the validator reports success if and only if all required fields are non-blank, every link field is empty or an absolute http/https URL, and (for Experience) `end_date` is not before `start_date`. Failure produces at least one message naming the offending field, and the repository receives no write call.

**Validates: Requirements 6.5**

### Property 4: Announcement HTML sanitization removes active content

*For any* HTML string saved as an Announcement, the stored value contains no `script` elements, no `on*` event-handler attributes, and no `javascript:` URLs, and sanitizing an already sanitized value returns the same value.

**Validates: Requirements 6.7**

### Property 5: Mapping preserves identity and fields

*For any* valid Parse record of any of the seven classes, the mapped model has `LegacyObjectId` equal to the record's `objectId`, and every mapped field equals the corresponding Parse field (after date normalization). Mapping the same record twice gives equal models.

**Validates: Requirements 8.2, 8.6**

### Property 6: Migration is idempotent

*For any* set of Parse records, running the migration twice against the same store leaves the store with the same rows as running it once, with no duplicate `LegacyObjectId`.

**Validates: Requirements 8.3**

### Property 7: Parse date shapes normalize to the same UTC instant

*For any* instant, `ParseDate.Normalize` returns the same UTC value for the object form `{"__type":"Date","iso":...}` and for the plain ISO string form, and formatting the result as ISO 8601 and normalizing again returns the same instant (round trip).

**Validates: Requirements 8.4**

### Property 8: Pagination returns every record exactly once

*For any* total record count and page size greater than zero, `ParseFetcher.FetchAllAsync` against a fake paged client returns every record exactly once, in server order.

**Validates: Requirements 8.5**

### Property 9: Dry-run writes nothing and reports accurate counts

*For any* set of Parse records, a dry run leaves the target store unchanged, and the report's `Fetched` count equals the number of records served.

**Validates: Requirements 8.7**

### Property 10: A failing record does not stop the others

*For any* set of records in which an arbitrary subset fails mapping or upsert, every non-failing record is written, each failing record appears in the report errors, and the failure count equals the size of the failing subset.

**Validates: Requirements 8.9**
