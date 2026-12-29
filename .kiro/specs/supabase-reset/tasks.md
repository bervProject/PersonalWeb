# Implementation Plan: Supabase Reset

## Overview

Rebuild PersonalWeb as a Supabase-backed monorepo: move the Vue static site into `web/`, add a Blazor (MudBlazor) admin that keeps secrets on the server, add a one-time Back4App to Supabase migrator, and delete the old API, test, Aspire, and React admin projects. The implementation language is C# (.NET 10) for the admin, data library, and migrator, and TypeScript for the web. Git history is reset in the last task so the whole result lands in one initial commit.

## Tasks

- [x] 1. Restructure the repository
  - [x] 1.1 Move the static site and remove obsolete projects
    - Copy `d:\Projects\my-personal-web` into `web/` without `.git`, `node_modules`, `dist`, `coverage`, `.kiro`, `.circleci`, `.do`, `.gitpod.yml`, `Dockerfile`, `nginx.conf`, `default.conf.template`, `.dockerignore`, and its `.github` folder
    - Delete `PersonalWeb.Api`, `PersonalWeb.Api.Test`, `PersonalWeb.Api.Integration.Test`, `PersonalWeb.AppHost`, `PersonalWeb.MigrationService`, `PersonalWeb.ServiceDefaults`, the React `PersonalWeb.Admin`, `docker-compose.yml`, `admin-vite-migration-plan.md`, `docs/portfolio-cms-plan.md`, `.bob/`, and the old workflows in `.github/workflows`
    - Keep `LICENSE` and `docs/Portfolio_CMS_SRS_v3.docx`
    - Remove the `.NET`-specific rules in `AGENTS.md` that no longer apply, and describe the new layout
    - _Requirements: 1.2, 1.3, 1.5_
  - [x] 1.2 Scaffold the .NET solution and projects
    - Create `PersonalWeb.slnx` containing `src/PersonalWeb.Data`, `admin/PersonalWeb.Admin`, `admin/PersonalWeb.Admin.Tests`, `tools/PersonalWeb.Migrator`, `tools/PersonalWeb.Migrator.Tests`
    - Target `net10.0` with `Nullable` and `ImplicitUsings` enabled in the new projects
    - Add packages: `supabase-csharp`, `FluentValidation`, `HtmlSanitizer`, `MudBlazor`; tests use `xunit`, `bunit`, `FsCheck.Xunit`, `Microsoft.AspNetCore.Mvc.Testing`
    - Confirm `dotnet build PersonalWeb.slnx` succeeds
    - _Requirements: 1.4_

- [x] 2. Define the Supabase schema
  - [x] 2.1 Write SQL migrations for the seven tables
    - Create `supabase/config.toml` and timestamped files in `supabase/migrations/`
    - Add a shared `set_updated_at()` trigger function and apply it to each table
    - Create `announcements`, `blogs`, `certifications`, `contacts`, `educations`, `experiences`, `researches` using the column list in the design, each with `id`, unique nullable `legacy_object_id`, `created_at`, `updated_at`
    - Enable RLS on each table and add a `public_read` select policy for `anon` and `authenticated`; add no write policies
    - Use the inferred columns first; after task 5.7 delivers the `schema` command, compare its output with the columns and add a follow-up migration for any extra Parse fields
    - _Requirements: 3.1, 3.2, 3.3_
  - [x] 2.2 Write RLS verification tests
    - Add a SQL or script-based test that applies the migrations to a Postgres container, switches to the `anon` role, and checks select succeeds and insert, update, and delete fail on all seven tables
    - _Requirements: 3.3, 3.4_

- [x] 3. Build the `PersonalWeb.Data` library
  - [x] 3.1 Create models and options
    - Add `ContentModel` (`Id`, `LegacyObjectId`, `CreatedAt`, `UpdatedAt`) and the seven entity models with `[Table]`/`[Column]` attributes matching the SQL columns
    - Add `SupabaseOptions` and `AdminOptions`
    - _Requirements: 3.1, 3.2_
  - [x] 3.2 Implement validators
    - Add a FluentValidation validator per model and `UrlRules.IsHttpUrl`
    - Required fields must be non-blank, link fields must be empty or absolute http/https URLs, and Experience `EndDate` must not be before `StartDate`
    - _Requirements: 6.5_
  - [x] 3.3 Write property test for validators
    - **Property 3: Validation accepts exactly the valid models**
    - **Validates: Requirements 6.5**
  - [x] 3.4 Implement `HtmlSanitizerService`
    - Wrap `HtmlSanitizer` to strip script elements, `on*` attributes, and `javascript:` URLs while keeping basic formatting and links
    - _Requirements: 6.7_
  - [x] 3.5 Write property test for HTML sanitization
    - **Property 4: Announcement HTML sanitization removes active content**
    - **Validates: Requirements 6.7**
  - [x] 3.6 Implement repositories
    - Define `IContentRepository<T>` and `IContentUpserter<T>`
    - Implement `SupabaseContentRepository<T>` mapping `PostgrestException` to `ContentStoreException` with a safe message, and `InMemoryContentRepository<T>` for tests
    - Add `AddSupabaseData()` DI extension that registers the Supabase client and repositories for all seven models
    - _Requirements: 6.1, 6.2, 6.3, 6.4, 6.6_

- [x] 4. Checkpoint: schema and data library
  - Ensure all tests pass and ask the user if questions arise.

- [x] 5. Build the Back4App migrator
  - [x] 5.1 Implement `ParseDate.Normalize`
    - Accept `{"__type":"Date","iso":"..."}`, a plain ISO string, or null, and return a UTC `DateTimeOffset?`
    - _Requirements: 8.4_
  - [x] 5.2 Write property test for date normalization
    - **Property 7: Parse date shapes normalize to the same UTC instant**
    - **Validates: Requirements 8.4**
  - [x] 5.3 Implement `IParseClient`, its HTTP implementation, and `ParseFetcher`
    - Send the `X-Parse-Application-Id` and `X-Parse-REST-API-Key` headers from configuration
    - Retry HTTP failures up to three times with backoff
    - Page with `skip` and `limit` until a page returns fewer than `limit` items
    - _Requirements: 8.5_
  - [x] 5.4 Write property test for pagination
    - **Property 8: Pagination returns every record exactly once**
    - **Validates: Requirements 8.5**
  - [x] 5.5 Implement record mappers
    - Add one `IRecordMapper<T>` per Content Entity using the Parse field names in the design, preserving `objectId` as `LegacyObjectId`
    - Report a warning when a mapped link fails URL validation but still migrate the row
    - _Requirements: 8.2, 8.6_
  - [x] 5.6 Write property test for mapping
    - **Property 5: Mapping preserves identity and fields**
    - **Validates: Requirements 8.2, 8.6**
  - [x] 5.7 Implement `MigrationRunner` and the CLI
    - Add the `schema` command that writes `GET /schemas` output to a JSON file
    - Add the `migrate` command with `--dry-run`, `--classes`, and `--batch-size`
    - Upsert through `IContentUpserter<T>` by `legacy_object_id`, continue after per-record failures, print a per-class report, and exit with code 1 when any record failed
    - Read credentials only from user-secrets and environment variables, and add `UserSecretsId` to the project
    - _Requirements: 8.1, 8.2, 8.3, 8.7, 8.8, 8.9_
  - [x] 5.8 Write property test for idempotent migration
    - **Property 6: Migration is idempotent**
    - **Validates: Requirements 8.3**
  - [x] 5.9 Write property test for dry-run
    - **Property 9: Dry-run writes nothing and reports accurate counts**
    - **Validates: Requirements 8.7**
  - [x] 5.10 Write property test for failure isolation
    - **Property 10: A failing record does not stop the others**
    - **Validates: Requirements 8.9**

- [x] 6. Checkpoint: migrator
  - Ensure all tests pass and ask the user if questions arise.

- [x] 7. Build the admin foundation and authentication
  - [x] 7.1 Set up the Blazor host
    - Create the Blazor Web App with Interactive Server rendering and MudBlazor services
    - Bind `SupabaseOptions` with `ValidateOnStart` so a missing key fails startup with a message naming the key only
    - Add `/healthz` as an anonymous health check, forwarded-headers support, and `DetailedErrors=false` for production
    - _Requirements: 4.1, 4.2, 4.4, 4.6_
  - [x] 7.2 Implement login, logout, and authorization
    - Add the static-SSR `Login.razor` page and the `/auth/login` and `/auth/logout` minimal API endpoints
    - Call Supabase Auth `grant_type=password` server-side, build claims, and sign in a cookie that is HttpOnly, Secure, and SameSite Lax with an 8 hour sliding expiry
    - Show a generic error on rejected credentials and create no session
    - Add `AdminRequirement`, `AdminRequirementHandler`, the `AdminOnly` policy, `/access-denied` returning 403, and require `AdminOnly` on all interactive pages
    - _Requirements: 5.1, 5.2, 5.3, 5.4, 5.5, 5.6_
  - [x] 7.3 Write property test for authorization policy
    - **Property 2: Admin authorization is exactly the allow-list or admin role**
    - **Validates: Requirements 5.4**
  - [x] 7.4 Write property test for secret isolation
    - **Property 1: Service-role key is never sent to the browser**
    - **Validates: Requirements 4.3**
  - [x] 7.5 Write integration tests for startup and authentication
    - Use `WebApplicationFactory<Program>` with a fake Supabase Auth handler to test the redirect to login, successful sign-in, rejected credentials, 403 for non-admins, sign-out, cookie attributes, `/healthz`, and a startup failure for each missing configuration key
    - _Requirements: 4.4, 4.6, 5.1, 5.2, 5.3, 5.4, 5.5, 5.6_

- [x] 8. Build the admin interface
  - [x] 8.1 Implement the layout and theme
    - Create `MainLayout.razor` with `MudAppBar`, a responsive `MudDrawer` listing the seven sections, a light/dark theme toggle, and a sign-out button
    - _Requirements: 7.1, 7.2, 7.5_
  - [x] 8.2 Implement shared components
    - Add the reusable list page pattern (`MudDataGrid` with search, sort, loading indicator, and empty state with a create action), `ConfirmDialog`, and `ErrorBanner`
    - _Requirements: 7.1, 7.3, 7.4, 6.6_
  - [x] 8.3 Implement Announcement, Blog, Contact, and Certification pages
    - Add list and create/edit pages that use the validators; the Announcement page sanitizes its HTML body before saving
    - _Requirements: 6.1, 6.2, 6.3, 6.4, 6.5, 6.6, 6.7_
  - [x] 8.4 Implement Education, Experience, and Research pages
    - Add list and create/edit pages that use the validators, with date pickers for start and end dates
    - _Requirements: 6.1, 6.2, 6.3, 6.4, 6.5, 6.6_
  - [x] 8.5 Write bUnit component tests
    - With a fake repository, cover list rendering, create, edit with `updated_at` change, delete after confirmation, validation messages without a repository write, the generic error banner on a store failure, the loading indicator, and the empty state
    - _Requirements: 6.1, 6.2, 6.3, 6.4, 6.5, 6.6, 7.3, 7.4_
  - [x] 8.6 Add the admin Dockerfile
    - Multi-stage build on `dotnet/sdk:10.0` and `aspnet:10.0`, non-root user, listening on port 8080, with a `.dockerignore`
    - _Requirements: 4.5_

- [x] 9. Switch the static website to Supabase
  - [x] 9.1 Add the Supabase client and content service
    - Replace `src/services/index.ts` with `src/services/supabase.ts` using `@supabase/supabase-js`, `VITE_SUPABASE_URL`, and `VITE_SUPABASE_ANON_KEY`
    - Add `src/services/content.ts` with one function per Content Entity, aliasing columns to the property names the views already use, and ordering Experience and Education by `start_date` descending and Certification by `expiration` then `achieved_date` descending
    - Add `web/.env.example`
    - _Requirements: 2.1, 2.4, 2.5_
  - [x] 9.2 Update views and components
    - Update `HomePage`, `BlogPage`, `CertificationPage`, `ExperiencePage`, `AboutPage`, `MyHeader`, and `MyFooter` to use the content service, keep `Promise.allSettled` so one failing dataset does not block the others, and remove `axios` if unused
    - _Requirements: 2.1, 2.3_
  - [x] 9.3 Update web tests and remove Back4App remnants
    - Add Vitest tests that mock the Supabase client for the ordering parameters and for one dataset failing while the others render
    - Fix or mock Cypress specs that depended on Back4App
    - Remove every Back4App URL, application id, and key from `web/`
    - _Requirements: 2.2, 2.3, 2.4, 2.5_

- [x] 10. Add CI/CD and documentation
  - [x] 10.1 Create workflows and Dependabot configuration
    - Add `web.yml` (lint, test, build on pull request; deploy `web/dist` to `gh-pages` with `force_orphan: true` on push to `main`, using `VITE_SUPABASE_*` repository variables)
    - Add `admin.yml` (restore, build, test the solution) and a CodeQL workflow
    - Add `dependabot.yml` for `npm` in `/web`, `nuget`, and `github-actions`
    - _Requirements: 2.6, 9.1, 9.2, 9.3_
  - [x] 10.2 Add repository smoke checks
    - Add a script run in CI that fails when the removed projects exist, when `parseapi.back4app.com` or `X-Parse-` appears outside `tools/PersonalWeb.Migrator`, or when `web/` contains `service_role`
    - _Requirements: 1.2, 2.2_
  - [x] 10.3 Write the README
    - Document the architecture, repository layout, required environment variables and secrets, Supabase setup, running the Migrator (including the `schema` step and `--dry-run`), local development, and Elastic Beanstalk deployment (environment properties, ALB health check path `/healthz`, stickiness, single-instance Data Protection note)
    - Recommend rotating the Back4App keys after migration
    - _Requirements: 10.1_

- [x] 11. Checkpoint: full solution
  - Run `dotnet build PersonalWeb.slnx`, `dotnet test`, and `yarn test` and `yarn build` in `web/`; ensure all pass and ask the user if questions arise.

- [x] 12. Reset git history
  - Confirm with the user that every task is done, then delete `.git`, run `git init -b main`, add the `origin` remote, stage files by explicit paths, and create one initial commit
  - Leave the force push to `origin` to the user
  - _Requirements: 1.1_

## Notes

- Tasks marked with `*` are optional and can be skipped for a faster first version. Property tests are linked one-to-one with the properties in the design.
- Property tests use FsCheck with `MaxTest` of at least 100 iterations and the tag `Feature: supabase-reset, Property N`.
- Task 2.1 depends on the real Back4App schema. The columns in the design are inferred from the Vue site, so run the Migrator `schema` command first and adjust the SQL and models if extra fields exist.
- Task 12 deletes git history and must only run after the user confirms. It does not push.

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1.1"] },
    { "id": 1, "tasks": ["1.2", "2.1", "9.1"] },
    { "id": 2, "tasks": ["2.2", "3.1", "5.1", "9.2"] },
    { "id": 3, "tasks": ["3.2", "3.4", "3.6", "5.2", "5.3", "5.5", "9.3"] },
    { "id": 4, "tasks": ["3.3", "3.5", "5.4", "5.6", "5.7", "7.1"] },
    { "id": 5, "tasks": ["4", "5.8", "5.9", "5.10", "7.2", "8.1", "8.2"] },
    { "id": 6, "tasks": ["6", "7.3", "7.4", "7.5", "8.3", "8.4", "8.6"] },
    { "id": 7, "tasks": ["8.5", "10.1", "10.2"] },
    { "id": 8, "tasks": ["10.3"] },
    { "id": 9, "tasks": ["11"] },
    { "id": 10, "tasks": ["12"] }
  ]
}
```
