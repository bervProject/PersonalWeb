# Requirements Document

## Introduction

This feature resets the PersonalWeb repository into a Supabase-backed monorepo. The existing static personal website (currently in `my-personal-web`) moves into this repository and reads from Supabase instead of Back4App. A new Blazor admin application manages the content and hides all database credentials on the server. A one-time migration tool copies the existing Back4App data into Supabase. The old .NET API, test projects, Aspire projects, and React admin are removed, and the git history restarts.

## Glossary

- **Repository**: The git repository at the PersonalWeb workspace root.
- **Static Website**: The Vue 3 + Bulma website located in the `web/` folder and published to GitHub Pages.
- **Admin Application**: The Blazor Web App (Interactive Server rendering) in `admin/PersonalWeb.Admin`, styled with MudBlazor.
- **Migrator**: The one-time console tool in `tools/PersonalWeb.Migrator` that copies Back4App data into Supabase.
- **Supabase**: The hosted PostgreSQL, PostgREST, and authentication platform used as the only database.
- **Back4App**: The Parse-based backend that currently stores the website data.
- **Supabase Schema**: The tables, triggers, and Row Level Security policies defined by SQL files in `supabase/migrations`.
- **RLS**: Row Level Security, the PostgreSQL feature that restricts which rows a database role can read or write.
- **Anon Key**: The public Supabase API key that maps to the `anon` database role.
- **Service-Role Key**: The private Supabase API key that bypasses RLS.
- **Content Entity**: One of Announcement, Blog, Certification, Contact, Education, Experience, or Research.
- **Admin User**: A Supabase Auth user whose `app_metadata.role` is `admin` or whose email is in the `Admin:AllowedEmails` configuration list.
- **Deployment Pipeline**: The GitHub Actions workflows in `.github/workflows`.
- **Legacy Object Id**: The Back4App `objectId` of a record, stored in the `legacy_object_id` column.
- **Parse Record**: A JSON object returned by the Back4App REST API for one Content Entity row.

## Requirements

### Requirement 1: Repository reset and layout

**User Story:** As the site owner, I want a clean repository containing only the parts I still use, so that I can manage the website and admin in one place.

#### Acceptance Criteria

1. THE Repository SHALL contain exactly one commit in its history after the reset.
2. THE Repository SHALL NOT contain the projects `PersonalWeb.Api`, `PersonalWeb.Api.Test`, `PersonalWeb.Api.Integration.Test`, `PersonalWeb.AppHost`, `PersonalWeb.MigrationService`, `PersonalWeb.ServiceDefaults`, or the React admin.
3. THE Repository SHALL contain the Static Website source under the `web/` folder without the git history of `my-personal-web`.
4. THE Repository SHALL contain a `PersonalWeb.slnx` solution that builds every .NET project in the Repository.
5. THE Repository SHALL retain the `LICENSE` file.

### Requirement 2: Static Website on Supabase

**User Story:** As a visitor, I want the website to show the same content as before, so that the move to Supabase does not change what I see.

#### Acceptance Criteria

1. WHEN a page of the Static Website loads, THE Static Website SHALL request its Content Entity data from Supabase using the Anon Key.
2. THE Static Website SHALL NOT contain the Back4App base URL, application id, or REST API key in its source or build output.
3. IF the request for one Content Entity dataset fails, THEN THE Static Website SHALL render the remaining datasets on the page.
4. WHEN the Static Website requests Experience or Education data, THE Static Website SHALL order the results by start date, newest first.
5. WHEN the Static Website requests Certification data, THE Static Website SHALL order the results by expiration date and then by achieved date, newest first.
6. WHEN a commit is pushed to the `main` branch, THE Deployment Pipeline SHALL build the Static Website and publish the output to the `gh-pages` branch.

### Requirement 3: Supabase schema and access rules

**User Story:** As the site owner, I want the database to be public-read and private-write, so that visitors can see content but only the admin can change it.

#### Acceptance Criteria

1. THE Supabase Schema SHALL define one table for each Content Entity through versioned SQL migration files.
2. THE Supabase Schema SHALL define a unique, nullable `legacy_object_id` column on each Content Entity table.
3. THE Supabase Schema SHALL enable RLS on each Content Entity table with a policy that allows the `anon` role to select rows.
4. IF a request that uses the Anon Key attempts to insert, update, or delete a row in a Content Entity table, THEN THE Supabase Schema SHALL reject the request.

### Requirement 4: Admin hosting and secret isolation

**User Story:** As the site owner, I want to host the admin on a service such as AWS Elastic Beanstalk without exposing the database connection, so that visitors and admin browsers never see database credentials.

#### Acceptance Criteria

1. THE Admin Application SHALL render its interactive components on the server using Blazor Interactive Server rendering.
2. THE Admin Application SHALL read the Supabase URL, Anon Key, and Service-Role Key only from server-side configuration or environment variables.
3. THE Admin Application SHALL NOT include the Service-Role Key in any HTTP response header or body sent to a browser.
4. THE Admin Application SHALL expose an anonymous `/healthz` endpoint that returns HTTP 200 while the application is running.
5. THE Repository SHALL contain a Dockerfile that builds and runs the Admin Application as a container listening on port 8080.
6. IF a required Supabase configuration value is missing, THEN THE Admin Application SHALL fail at startup with an error message that names the missing configuration key without printing any secret value.

### Requirement 5: Admin authentication and authorization

**User Story:** As the site owner, I want only authorized people to sign in to the admin, so that nobody else can change my content.

#### Acceptance Criteria

1. WHEN an unauthenticated user requests an admin page, THE Admin Application SHALL redirect the user to the login page.
2. WHEN a user submits credentials that Supabase Auth accepts and the user is an Admin User, THE Admin Application SHALL create a cookie session and redirect the user to the home page.
3. IF Supabase Auth rejects the submitted credentials, THEN THE Admin Application SHALL show a generic invalid-credentials message and create no session.
4. IF an authenticated user is not an Admin User, THEN THE Admin Application SHALL deny access with HTTP 403.
5. WHEN a signed-in user chooses to sign out, THE Admin Application SHALL end the cookie session and redirect the user to the login page.
6. THE Admin Application SHALL issue the session cookie with the HttpOnly and Secure attributes and a SameSite value of Lax or stricter.

### Requirement 6: Admin content management

**User Story:** As the site owner, I want to create, edit, and delete every kind of content in the admin, so that I can keep my website current without touching the database directly.

#### Acceptance Criteria

1. WHEN an Admin User opens the page of a Content Entity, THE Admin Application SHALL display the stored records of that Content Entity in a sortable list.
2. WHEN an Admin User submits a valid new record, THE Admin Application SHALL store the record in Supabase and show it in the list.
3. WHEN an Admin User submits a valid edit of an existing record, THE Admin Application SHALL update the record in Supabase and set its `updated_at` value to the current time.
4. WHEN an Admin User confirms the deletion of a record, THE Admin Application SHALL delete the record from Supabase and remove it from the list.
5. IF an Admin User submits a record with a blank required field, an invalid link, or an Experience end date earlier than its start date, THEN THE Admin Application SHALL show a message for each invalid field and make no write to Supabase.
6. IF a Supabase request fails while an Admin User lists, saves, or deletes a record, THEN THE Admin Application SHALL show a generic error message and log the failure details on the server only.
7. WHEN an Admin User saves an Announcement, THE Admin Application SHALL remove script elements, event-handler attributes, and `javascript:` URLs from its HTML body before storing it.

### Requirement 7: Admin styling

**User Story:** As the site owner, I want the admin to look clean and be usable on any screen, so that managing content is pleasant.

#### Acceptance Criteria

1. THE Admin Application SHALL use MudBlazor components for its layout, lists, forms, and dialogs.
2. THE Admin Application SHALL provide a navigation drawer that lists all seven Content Entity pages and collapses on narrow screens.
3. WHILE a list or save operation is in progress, THE Admin Application SHALL display a progress indicator.
4. WHEN a Content Entity list contains no records, THE Admin Application SHALL display an empty-state message with an action to create a record.
5. WHEN an Admin User toggles the theme control, THE Admin Application SHALL switch between a light and a dark theme.

### Requirement 8: Back4App to Supabase migration

**User Story:** As the site owner, I want to copy my existing Back4App data into Supabase once, so that I keep all my content after the move.

#### Acceptance Criteria

1. WHEN the Migrator runs the `schema` command, THE Migrator SHALL write the Back4App class schema to a JSON file.
2. WHEN the Migrator runs the `migrate` command, THE Migrator SHALL map each Parse Record of Announcement, Blog, Certification, Contact, Education, Experience, and Research to the matching Supabase table row.
3. WHEN the Migrator runs the `migrate` command more than once on the same data, THE Migrator SHALL leave the same set of rows in Supabase as after the first run and create no duplicate rows.
4. WHEN the Migrator reads a Parse date, THE Migrator SHALL convert both the object form with an `iso` property and the plain ISO string form to the same UTC timestamp.
5. WHEN a Back4App class contains more records than one page returns, THE Migrator SHALL fetch every page and process every record exactly once.
6. WHEN the Migrator writes a row, THE Migrator SHALL store the Parse Record `objectId` in the `legacy_object_id` column.
7. WHERE the `--dry-run` option is set, THE Migrator SHALL write no rows to Supabase and report the number of records fetched for each class.
8. THE Migrator SHALL read Back4App and Supabase credentials only from user-secrets or environment variables.
9. IF a single record fails to map or to write, THEN THE Migrator SHALL continue with the remaining records, list the failed record in its report, and exit with a non-zero code.

### Requirement 9: Continuous integration

**User Story:** As the site owner, I want automatic builds, tests, and dependency updates, so that regressions are caught early.

#### Acceptance Criteria

1. WHEN a pull request is opened, THE Deployment Pipeline SHALL lint, test, and build the Static Website.
2. WHEN a pull request is opened, THE Deployment Pipeline SHALL build and test every .NET project in `PersonalWeb.slnx`.
3. THE Repository SHALL configure Dependabot for the `npm` ecosystem in `web/`, the `nuget` ecosystem, and `github-actions`.

### Requirement 10: Documentation

**User Story:** As the site owner, I want written setup instructions, so that I can run and deploy the system again later.

#### Acceptance Criteria

1. THE Repository SHALL contain a README that describes the architecture, the required environment variables and secrets, how to run the Migrator, and how to deploy the Admin Application to AWS Elastic Beanstalk.
