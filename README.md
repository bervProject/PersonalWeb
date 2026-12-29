# PersonalWeb

Personal portfolio backed by Supabase. A static Vue site shows the content, and a Blazor admin edits it.

## Architecture

```
Browser ──(anon key, read-only)──────────► Supabase (PostgreSQL + RLS)
                                               ▲
Admin browser ─► Blazor admin (server) ────────┘  service-role key stays on the server
```

- **Static site** (`web/`): Vue 3, Bulma, Vite, TypeScript. Reads content with `@supabase/supabase-js` and the public anon key. Published to GitHub Pages (`gh-pages` branch).
- **Admin** (`admin/PersonalWeb.Admin`): Blazor Web App (Interactive Server) with MudBlazor on .NET 10. Signs in through Supabase Auth on the server, writes content with the service-role key, and never sends that key to the browser.
- **Data library** (`src/PersonalWeb.Data`): models, FluentValidation validators, HTML sanitizer, and the Supabase repositories.
- **Migrator** (`tools/PersonalWeb.Migrator`): one-time Back4App to Supabase console tool.
- **Database** (`supabase/`): versioned SQL migrations. Every content table has Row Level Security with a `public_read` `select` policy and no write policies.

Content entities: Announcement, Blog, Certification, Contact, Education, Experience, Research.

## Repository layout

```
admin/PersonalWeb.Admin          Blazor admin
admin/PersonalWeb.Admin.Tests    admin tests (xunit, bUnit, FsCheck)
src/PersonalWeb.Data             shared data library
tools/PersonalWeb.Migrator       Back4App -> Supabase migrator
tools/PersonalWeb.Migrator.Tests migrator tests
supabase/config.toml             Supabase CLI config
supabase/migrations/             timestamped SQL migrations
supabase/tests/                  RLS verification (run-rls-tests.ps1, rls_verification.sql)
web/                             static site
scripts/smoke-checks.sh          repository guard checks run in CI
docs/Portfolio_CMS_SRS_v3.docx   requirements (reference only)
Dockerfile                       admin image (build context = repo root)
PersonalWeb.slnx                 .NET solution
```

## Configuration

Never commit secrets. Use user-secrets locally and environment variables in deployment. Nested keys use `__` in environment variables.

### Admin

| Key | Purpose |
| --- | --- |
| `Supabase__Url` | Supabase project URL (required) |
| `Supabase__AnonKey` | Public anon key (required) |
| `Supabase__ServiceRoleKey` | Service-role key, server only (required) |
| `Supabase__Schema` | Postgres schema for content tables (optional, default `api`) |
| `Admin__AllowedEmails__0`, `Admin__AllowedEmails__1`, ... | Emails allowed to use the admin |

Startup fails with a message naming the missing key if a required value is absent.

### Migrator

| Key | Purpose |
| --- | --- |
| `Back4App__ApplicationId` | Back4App application id |
| `Back4App__RestApiKey` | Back4App REST API key |
| `Supabase__Url` | Supabase URL (not needed for `--dry-run`) |
| `Supabase__ServiceRoleKey` | Service-role key (not needed for `--dry-run`) |

`Back4App__BaseUrl` is optional.

### Static site

Set in `web/.env.local` for local work (copy `web/.env.example`; restart `yarn dev` after changes, because a missing value leaves the page blank) and as GitHub repository **variables** for the deploy workflow:

- `VITE_SUPABASE_URL`
- `VITE_SUPABASE_ANON_KEY`

These are public values. Never put the service-role key in `web/`.

## Supabase setup

1. Create a Supabase project.
2. Apply the migrations in `supabase/migrations/` in order. With the Supabase CLI: `supabase link --project-ref <ref>` then `supabase db push`.
3. Create the admin user(s) in Supabase Auth (email and password) and list their emails in `Admin__AllowedEmails__N`.
4. Copy the project URL, anon key, and service-role key into the configuration above.
5. Expose the `api` schema: Dashboard > Settings > API > Exposed schemas, add `api`. Without this, requests fail with PGRST106 (invalid schema). Locally, `supabase/config.toml` already lists it.

All content tables, the `set_updated_at()` function, policies, and grants live in the `api` schema. The `public` schema is intentionally unused. The web client (`db: { schema: 'api' }`) and the .NET client (`Supabase__Schema`, default `api`) both target `api`.

Schema changes are new timestamped files in `supabase/migrations/`. Do not edit applied migrations.

### RLS tests

Requires Docker. The script applies the migrations to a throwaway Postgres container and checks that `anon` can read but not write on all seven tables in the `api` schema:

```powershell
pwsh supabase/tests/run-rls-tests.ps1
```

## Migrating from Back4App

Run from the repo root. Store credentials with user-secrets (or use environment variables):

```
dotnet user-secrets set "Back4App:ApplicationId" "<id>" --project tools/PersonalWeb.Migrator
dotnet user-secrets set "Back4App:RestApiKey" "<key>" --project tools/PersonalWeb.Migrator
dotnet user-secrets set "Supabase:Url" "<url>" --project tools/PersonalWeb.Migrator
dotnet user-secrets set "Supabase:ServiceRoleKey" "<key>" --project tools/PersonalWeb.Migrator
```

1. **Inspect the schema.** Writes the Back4App schema to a JSON file (default `back4app-schema.json`). Compare it with the SQL columns and add a new migration for any extra fields.
   ```
   dotnet run --project tools/PersonalWeb.Migrator -- schema [--out back4app-schema.json]
   ```
2. **Dry run.** Fetches and maps records and prints counts and warnings without writing. Supabase settings are not needed.
   ```
   dotnet run --project tools/PersonalWeb.Migrator -- migrate --dry-run
   ```
3. **Migrate.**
   ```
   dotnet run --project tools/PersonalWeb.Migrator -- migrate [--classes Blog,Contact] [--batch-size 100]
   ```

Records are upserted by `legacy_object_id`, so the command can be re-run safely. A failing record does not stop the others. The tool prints a per-class report (`fetched`, `written`, `failed`) and exits with code 1 if any record failed, 2 for usage or missing configuration.

**After the migration, rotate the Back4App keys.** Only `tools/PersonalWeb.Migrator` may reference Back4App.

## Local development

```
dotnet build PersonalWeb.slnx
dotnet test
```

Admin (set the configuration with user-secrets first):

```
dotnet user-secrets set "Supabase:Url" "<url>" --project admin/PersonalWeb.Admin
dotnet user-secrets set "Supabase:AnonKey" "<key>" --project admin/PersonalWeb.Admin
dotnet user-secrets set "Supabase:ServiceRoleKey" "<key>" --project admin/PersonalWeb.Admin
dotnet user-secrets set "Admin:AllowedEmails:0" "you@example.com" --project admin/PersonalWeb.Admin
dotnet run --project admin/PersonalWeb.Admin
```

Static site (run from `web/`):

```
yarn install
yarn dev
yarn test
yarn build
```

Repository checks (also run in CI): `bash scripts/smoke-checks.sh`.

## Deployment

### Static site

The `web.yml` workflow lints, tests, and builds on pull requests. On push to `main` it publishes `web/dist` to the `gh-pages` branch. Set the `VITE_SUPABASE_URL` and `VITE_SUPABASE_ANON_KEY` repository variables first.

### Admin on AWS Elastic Beanstalk

The `Dockerfile` at the repo root builds the admin image and listens on port 8080 as a non-root user. The build context must be the repo root:

```
docker build -t personalweb-admin .
docker run --rm -p 8080:8080 \
  -e Supabase__Url=... -e Supabase__AnonKey=... -e Supabase__ServiceRoleKey=... \
  -e Admin__AllowedEmails__0=you@example.com personalweb-admin
```

For Elastic Beanstalk, use the Docker platform and:

- **Environment properties:** `Supabase__Url`, `Supabase__AnonKey`, `Supabase__ServiceRoleKey`, `Admin__AllowedEmails__0` (and further indexes).
- **Health check:** set the ALB target group health check path to `/healthz`.
- **Stickiness:** enable load balancer cookie stickiness. Blazor Server keeps a circuit on one instance.
- **Instances:** use a single instance. Data Protection keys (which protect the sign-in cookie) are stored on the instance by default, so a restart or a second instance invalidates sessions. To scale out, persist the keys in shared storage.
- **TLS:** terminate TLS at the load balancer. The app honors `X-Forwarded-For` and `X-Forwarded-Proto`, and the auth cookie is `Secure`.

### CI

- `web.yml`: web lint, test, build, deploy.
- `admin.yml`: smoke checks, then restore, build, and test the solution.
- `codeql-analysis.yml`: CodeQL scanning.
- `dependabot.yml`: npm (`/web`), NuGet, and GitHub Actions updates.

## License

See [LICENSE](LICENSE).
