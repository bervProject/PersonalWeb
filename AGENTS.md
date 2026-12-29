# AGENTS.md

This file provides guidance to agents when working with code in this repository.

## Stack

- **Static site** (`web/`): Vue 3 + Bulma, Vite, TypeScript, Vitest, Cypress, Yarn. Published to GitHub Pages (`gh-pages` branch). Reads content from Supabase with `@supabase/supabase-js` and the public anon key.
- **Admin** (`admin/PersonalWeb.Admin`): Blazor Web App (Interactive Server) with MudBlazor, .NET 10. Holds the Supabase service-role key on the server only. Deployed as a Docker container (port 8080) to AWS Elastic Beanstalk.
- **Data library** (`src/PersonalWeb.Data`): models, FluentValidation validators, HTML sanitizer, `IContentRepository<T>` and the Supabase implementation.
- **Migrator** (`tools/PersonalWeb.Migrator`): one-time Back4App to Supabase console tool.
- **Database** (`supabase/`): versioned SQL migrations and `config.toml`. PostgreSQL with Row Level Security: public read, no public write.

## Layout

```
admin/PersonalWeb.Admin, admin/PersonalWeb.Admin.Tests
src/PersonalWeb.Data
tools/PersonalWeb.Migrator, tools/PersonalWeb.Migrator.Tests
supabase/migrations
web/
docs/Portfolio_CMS_SRS_v3.docx   (reference only)
PersonalWeb.slnx
```

The old ASP.NET Core API, OData layer, EF Core, Aspire, and React admin have been removed. Do not reintroduce them.

## Commands

### .NET (from repo root)
```
dotnet build PersonalWeb.slnx
dotnet test
```

### Web (must run from `web/`)
```
yarn install
yarn test
yarn build
yarn dev
```

## Rules

- Never put the Supabase service-role key, Back4App keys, or any secret in `web/`, source files, logs, or HTTP responses. Use user-secrets or environment variables (`Supabase__ServiceRoleKey`, and so on).
- The only code allowed to mention Back4App or `X-Parse-` is `tools/PersonalWeb.Migrator`.
- Every content table has RLS enabled with a `public_read` select policy and no write policies. Writes go through the admin with the service-role key.
- Schema changes are new timestamped files in `supabase/migrations/`; do not edit applied migrations.
- Content entities: Announcement, Blog, Certification, Contact, Education, Experience, Research. Each has `id`, unique nullable `legacy_object_id`, `created_at`, `updated_at`.

## Code Style

### C#
- New projects target `net10.0` with `Nullable` and `ImplicitUsings` enabled.
- Namespace matches the project name and folder (`PersonalWeb.Data.Repositories`).
- Tests use xUnit, bUnit, and FsCheck (property tests, at least 100 iterations).

### TypeScript/Vue
- Strict TypeScript. Follow the ESLint and Prettier configs in `web/`.
