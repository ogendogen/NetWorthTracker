# NetWorthTracker Architecture

## Repository Layout

| Area              | Location                                                                                | Responsibility                                                                            |
| ----------------- | --------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------- |
| API               | `NetWorthTracker.Api/NetWorthTracker.Api`                                               | .NET 10 HTTP API, composition root, controllers, JWT, and net-worth snapshots.          |
| Application       | `NetWorthTracker.Api/NetWorthTracker.Application`                                       | CQRS/MediatR commands, handlers, application models, and authentication services.         |
| Domain            | `NetWorthTracker.Api/NetWorthTracker.Domain`                                            | Domain models and repository contracts; no infrastructure dependencies.                   |
| Infrastructure    | `NetWorthTracker.Api/NetWorthTracker.Infrastructure`                                    | EF Core/PostgreSQL persistence, migrations, DbContext, and repository implementations.    |
| Integration tests | `NetWorthTracker.Api/NetWorthTracker.IntegrationTests/NetWorthTracker.IntegrationTests` | Full-stack API tests using TUnit, `WebApplicationFactory`, and PostgreSQL Testcontainers. |
| SPA               | `NetWorthTracker.Spa`                                                                   | Angular 21 standalone SPA using Angular Material.                                         |
| Project guidance  | `.github/copilot-instructions.md`                                                       | Required Angular, TypeScript, accessibility, and local architecture rules.                |

## Local Development

Start PostgreSQL before running the API:

```bash
docker compose -f devops/docker-compose.yml up -d postgres
```

The Compose service exposes PostgreSQL on `localhost:5432` with database, user, and password `networthtracker`. The named `postgres-data` volume keeps data between container restarts.

Before running the API or EF tooling, decrypt the encrypted development secrets file from the repository root:

```powershell
sops decrypt NetWorthTracker.Api/NetWorthTracker.Api/appsettings.secrets.Development.enc.json `
  > NetWorthTracker.Api/NetWorthTracker.Api/appsettings.secrets.Development.json
```

Apply the checked-in EF Core migration from `NetWorthTracker.Api/NetWorthTracker.Infrastructure`:

```powershell
dotnet ef database update
```

`NetWorthTrackerDbContextFactory` is used by EF tooling. It walks up from the current directory to find the API project's configuration files, including the local `appsettings.secrets.Development.json`, then loads environment variables as overrides. Use `dotnet ef migrations add <MigrationName>` from the same directory when adding migrations.

### SOPS Configuration

The API keeps the encrypted source secrets in the committed environment-specific files `appsettings.secrets.Development.enc.json` and `appsettings.secrets.Production.enc.json`. Plaintext files matching `appsettings.secrets.*.json` are ignored by Git, copied only to local build output, and excluded from publish output. Decrypt an encrypted file into its corresponding plaintext file before starting the API:

```powershell
sops decrypt appsettings.secrets.Development.enc.json > appsettings.secrets.Development.json
```

At startup, the API selects and loads `appsettings.secrets.{Environment}.json`. Environment variables and command-line arguments are reapplied afterward and retain higher precedence. Startup fails when the plaintext file is unavailable. SOPS is required only when creating that local plaintext file, not while the API is running.

SOPS on Windows discovers age keys at `%APPDATA%\sops\age\keys.txt`. Keep private age keys outside the repository and make the required key available to every developer or deployment identity that decrypts secrets. Production should use a dedicated recipient and controlled key distribution rather than the development private key, and securely materialize the plaintext file before application startup.

Start the API from the repository root:

```bash
dotnet run --project NetWorthTracker.Api/NetWorthTracker.Api --launch-profile https
```

The profile listens on both `https://localhost:7063` and `http://localhost:5062`.

In Development, Scalar starts with the API and is available at `https://localhost:7063/scalar/v1`. The HTTPS launch profile opens this API reference automatically. Scalar reads the development OpenAPI document at `/openapi/v1.json`.

Start the SPA yourself:

```bash
cd NetWorthTracker.Spa
npm start
```

The SPA defaults to `https://localhost:4200`. Before the first start, each developer installs mkcert, runs `mkcert -install`, and generates their own certificate from `NetWorthTracker.Spa` (Git Bash):

```bash
mkdir -p ssl/dev
mkcert -cert-file ssl/dev/localhost.pem -key-file ssl/dev/localhost-key.pem localhost 127.0.0.1 ::1
```

Angular's development server reads these paths from `angular.json`. Both generated files are ignored by Git; do not share certificates or private keys. See the SPA README for first-time setup and Firefox certificate trust troubleshooting. The ASP.NET Core HTTPS certificate is separate and must be trusted separately when using the HTTPS API URL.

### Integration Tests

The integration suite starts the real API in-process and provisions a disposable PostgreSQL 18 container through Testcontainers. The shared test fixture applies the checked-in EF Core migrations and seeds one BCrypt-backed user before exercising login, JWT validation, and the protected data endpoint. It does not connect to or modify the persistent Compose development database. The fixture replaces `IEmailService` with an in-memory `RecordingEmailService` so tests never reach SMTP and can read the confirmation or reset token that would have been emailed; it also supplies a `FrontendUrl` value for reset links.

Docker must be running. Execute the suite from the repository root:

```bash
dotnet run --project NetWorthTracker.Api/NetWorthTracker.IntegrationTests/NetWorthTracker.IntegrationTests/NetWorthTracker.IntegrationTests.csproj --configuration Release --
```

Testcontainers assigns a random host port and removes the database container after the TUnit session. Keep integration tests independent after fixture seeding so they can run in parallel against the session-scoped database.

### API URL and CORS

- Development SPA configuration is in `NetWorthTracker.Spa/src/environments/environment.ts`.
- It intentionally uses `http://localhost:5062`. The local ASP.NET development HTTPS certificate may be untrusted by a browser; a failed TLS handshake appears as a browser CORS failure with a null status and no response headers.
- In Development, the API does not redirect HTTP to HTTPS so CORS preflight requests can reach the CORS middleware.
- Outside Development, the API redirects HTTP to HTTPS.
- The named API CORS policy `SpaDevelopment` permits the Angular development origins on ports `4200` and `4201`, over HTTP and HTTPS. Add an explicit origin when using a different SPA port.
- For local HTTPS, trust the developer certificate with `dotnet dev-certs https --trust`, then change the development API URL only if HTTPS is deliberately required.

## API Contract

All API routes are root-level routes, with no `/api` prefix.

| Endpoint                       | Auth       | Current behavior                                                                                                                                                                                                                                   |
| ------------------------------ | ---------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `POST /login`                  | Anonymous  | Verifies a persisted user's BCrypt password. Returns `accessToken`, `expiresAt`, and `userName`; otherwise returns `401`.                                                                                                                          |
| `POST /register`               | Anonymous  | Accepts `username`, `password`, and `email`, persists a BCrypt-hashed user, and returns HTTP 200 with `success`. It does not issue a session.                                                                                                      |
| `GET /confirm-email?token=...` | Anonymous  | Validates a 24-hour `email_confirmation` JWT, marks the email confirmed, and redirects to the SPA `/email-confirmed` or `/email-confirmation-failed` page.                                                                                         |
| `POST /forgot-password`        | Anonymous  | Accepts `email`. Always returns an empty HTTP 200 response for a well-formed email so the response never reveals whether an account exists; emails a reset link only when a confirmed user matches. Returns `400` only for validation failures. |
| `POST /reset-password`         | Anonymous  | Accepts `token`, `password`, and `confirmPassword`. Validates the 1-hour `password_reset` JWT and password rules, BCrypt-hashes and stores the new password, and returns `success`; invalid or expired tokens return `400`.                        |
| `GET /data` | Bearer JWT | Latest non-empty entry summary by financial date, or `204` if none exists. |
| `GET /net-worth-entries` | Bearer JWT | `entries` and `hasMore`, 25 dates per page, newest first. Optional inclusive `from` and `to`, `page` starting at 1 and `definitionId` for a single balance alongside totals. |
| `GET /net-worth-entries/{id}` | Bearer JWT | The caller's entry with current definition names, kinds, amounts and the edit version. |
| `GET /net-worth-entries/previous?date=YYYY-MM-DD` | Bearer JWT | Closest non-empty entry strictly before the given date, or `204`. |
| `POST /net-worth-entries` | Bearer JWT | Record `entryDate` and `values` (`definitionId`, `amount`) for all active definitions. Returns `201`, the entry and its `Location`. |
| `PUT /net-worth-entries/{id}` | Bearer JWT | Same payload plus the original `version`. Returns `200` with a new version. |
| `DELETE /net-worth-entries/{id}?version=...` | Bearer JWT | Deletes the entry and its balances, not its definitions. Returns `204`. |
| `GET /financial-definitions?kind=asset` | Bearer JWT | Lists active definitions of the requested kind (`asset` or `liability`) by name. Use `includeArchived=true` to include archived items. |
| `GET /financial-definitions/{id}` | Bearer JWT | Returns one of the caller's definitions or `400` with an `id` validation error when it is missing, foreign, or not a number. |
| `POST /financial-definitions` | Bearer JWT | Accepts `kind`, `name`, and optional `notes`. Returns `201` with the definition and its GET URL in `Location`. |
| `PUT /financial-definitions/{id}` | Bearer JWT | Replaces the caller's definition `name` and `notes` and returns `200`. Keeps the ID and kind. Missing or null notes clear the field. |
| `POST /financial-definitions/{id}/archive` | Bearer JWT | Hides the definition from new entries, preserving its name reservation and history. Returns `204`. |
| `POST /financial-definitions/{id}/restore` | Bearer JWT | Restores the same definition ID to the active list. Returns `204`. |
| `GET /financial-definitions/{id}/deletion-impact` | Bearer JWT | Returns the current `name`, `affectedEntries`, `emptyEntries` and a `confirmation` tied to the definition and affected entry versions. |
| `DELETE /financial-definitions/{id}?confirmation=...` | Bearer JWT | Permanently removes only this definition and its balances. Returns `204`. The preview confirmation is required for referenced definitions; a stale or missing confirmation returns `400` with `deletion_impact_changed`. |

Definition responses contain `id`, `kind`, `name`, `notes` and `isArchived`. These endpoints return `401` if the bearer token lacks a valid `user_id` claim and `400` (`ValidationProblemDetails`) for invalid input. Missing and foreign definition IDs share `definition_not_found`; duplicate names return `duplicate_name`. The `name` (100) and `notes` (500) limits are published as `maxLength` on the create and update schemas in OpenAPI. See [financial-definitions.http](../NetWorthTracker.Api/NetWorthTracker.Api/financial-definitions.http) and [net-worth-entries.http](../NetWorthTracker.Api/NetWorthTracker.Api/net-worth-entries.http).

Entry writes use the same `400` problem format. A `duplicate_entry_date` includes `existingId` so the user can open the conflicting entry. `entry_modified` requires a fresh version and `definitions_changed` requires reviewing the applicable definitions. Missing and foreign entries share `entry_not_found`. Dates use `YYYY-MM-DD` and must not exceed today in `Europe/Warsaw`. PLN amounts are non-negative decimals with at most two fractional digits. Responses transmit monetary values as decimal strings to preserve precision in JavaScript. The SPA uses integer grosz for arithmetic.

### Net worth snapshots

The `AddNetWorthEntries` migration adds `IsArchived`, `net_worth_entries` (unique by owner and date) and `net_worth_entry_values` (one `numeric(18,2)` balance per entry and definition). Composite foreign keys enforce common ownership. All financial writes take a PostgreSQL transaction-scoped advisory lock per owner so checking a version, definition set or deletion preview and applying the change is atomic. The application derives assets, liabilities and net worth from recorded balances, never from today's active list.

New entries, even backdated ones, require exactly the current active definitions. Edits keep their original surviving definitions, including archived ones. Permanent deletion updates affected versions and preserves dates even when the last balance disappears. Such dates have null totals, can be refilled using active definitions and are skipped for dashboard and copy-previous queries. A recorded zero counts as data. A definition filter adds `amount` to each date; it is null when that definition was not recorded.

JWT configuration lives under the `Jwt` section. The signing key is loaded from the active environment's local plaintext secrets file and can be overridden through the `Jwt__SigningKey` environment variable. The API fails at startup when the resolved production signing key is empty. Use a stable production secret so API restarts do not invalidate existing tokens.

The API reads `ConnectionStrings:DefaultConnection` from the active local plaintext secrets file or the higher-precedence `ConnectionStrings__DefaultConnection` environment variable. Development points to the Compose PostgreSQL service at `localhost:5432`; deployed environments must provide an appropriate connection string. The API registers `NetWorthTrackerDbContext` with Npgsql, `IUserRepository` with `UserRepository`, and `ITokenService` with `TokenService` in the API composition root.

### Backend Architecture

The backend follows a dependency direction of API -> Infrastructure -> Application -> Domain:

- Domain contains the `User` model and `IUserRepository` contract.
- Application contains the login request/response models, `LoginCommand`, its `IRequestHandler`, JWT settings, and token service. MediatR scans the assembly marked by `ApplicationAssemblyMarker`; new handlers belong in this layer.
- Infrastructure contains EF Core configuration, `NetWorthTrackerDbContext`, the design-time factory, migrations, and the BCrypt-backed `UserRepository` implementation.
- API composes these services, configures authentication/database/MediatR, and exposes controllers.

The initial `users` table has a generated UUID primary key, required `Login` (maximum 32), `PasswordHash` (maximum 256), `Email` (maximum 320), `IsEmailConfirmed`, and `CreatedAt` columns. `Login` and `Email` each have unique indexes; UUIDs use `gen_random_uuid()` and `CreatedAt` uses `CURRENT_TIMESTAMP`.

The `AddFinancialDefinitions` migration creates `financial_definitions`, with a stable `bigint` identity primary key (a .NET `long`, JSON number) and a `UserId` foreign key. The controller reads the owner's user UUID from the `user_id` JWT claim (no database lookup per request); every definition read and write is scoped to that owner. A unique PostgreSQL index on `(UserId, Kind, NameKey)` prevents duplicates even during concurrent writes. Create and update handlers check `NameExistsAsync` first to return `duplicate_name` without a failed statement, and the repository still maps the unique-index violation to `DuplicateFinancialDefinitionNameException` for the race between check and write. `UpdateAsync` is a single owner-scoped `ExecuteUpdateAsync`, so no concurrency token is needed. Names are trimmed (1 to 100 characters) and compared using an invariant uppercase key; optional notes are limited to 500 characters. `FinancialDefinition.NameMaxLength` and `NotesMaxLength` are the backend source for those limits. The domain model and repository contract are in Domain, commands and queries are in Application, and the EF mapping and repository implementation are in Infrastructure.

`POST /login` is database-backed: the repository looks up the login and verifies the supplied password with BCrypt, then the application handler loads the user's UUID and creates a JWT response whose `sub`/name claims carry the login and whose `user_id` claim (`TokenService.UserIdClaimType`) carries the UUID. `POST /register` checks for an existing login or email, hashes the password with BCrypt, and persists the user before returning a success flag. Registration does not issue a JWT or create a session. Input validation and stable HTTP mapping for duplicate-user failures are not implemented yet.

Email-confirmation and password-reset links use purpose-scoped JWTs issued by `TokenService` with the same `Jwt` signing key, issuer, and audience as login tokens. Each token carries the user's email and a `purpose` claim (`email_confirmation`, 24 hours; `password_reset`, 1 hour); validation rejects a token presented for the wrong purpose. Reset tokens are stateless, so a reset link remains usable until it expires even after a successful reset. `ForgotPasswordCommandHandler` looks the user up by email and sends `IEmailService.SendPasswordResetEmail` only when the account exists and its email is confirmed, but always returns success. The reset email links directly to `{FrontendUrl}/reset-password?token=...`. `ResetPasswordCommandHandler` validates the token, then `UserRepository.UpdatePasswordByEmailAsync` BCrypt-hashes and stores the new password. `ResetPasswordCommandValidator` reuses the shared `ApplyPasswordRules` extension and requires `confirmPassword` to equal `password`; `SensitiveFields` redacts `Password`, `ConfirmPassword`, and `Token` from handler logs.

The API uses Microsoft.Extensions.Logging with console output and OpenTelemetry OTLP/HTTP log export to Seq. Log levels use the existing `Logging` configuration in `appsettings.json`; the exporter uses `Seq:ApiUrl` and `Seq:ApiKey`. Resource settings, scope inclusion, and formatted-message inclusion are configured in the outer `AddOpenTelemetry` callback before exporter initialization. Only endpoint, protocol, and headers are configured inside `AddOtlpExporter`. `HttpRequestLoggingMiddleware` records the HTTP method, path, final status code, and elapsed milliseconds for each completed request. It logs unhandled exceptions with a `500` result before rethrowing them and does not include query strings or request/response bodies.

Activity tracking includes `TraceId`, `SpanId`, and `ParentId` in logging scopes. With `IncludeScopes` enabled, new logs emitted within an active request carry these properties alongside native OTLP trace metadata. Seq exposes native trace metadata through its Trace menu and `@TraceId` expression (`@tr` in compact JSON); scope properties also appear in the event property list. Logs outside an active activity, such as startup logs, need not have trace IDs. Request-span export, audit logging, and a dedicated logging table are not configured.

The backend solution centralizes `StyleCop.Analyzers` in `NetWorthTracker.Api/Directory.Build.props`, and the shared `NetWorthTracker.Api/.editorconfig` preserves the existing modern C# conventions: file-scoped namespaces, underscore-prefixed private fields, no mandatory file headers, no mandatory `this.` prefixes, and no required trailing commas. Keep StyleCop active for all other diagnostics.

The middleware order is intentional:

1. HTTP request result logging.
2. Development OpenAPI mapping.
3. Development Scalar API reference mapping.
4. HTTPS redirection outside Development.
5. CORS.
6. Authentication.
7. Authorization.
8. Controllers.

## SPA Structure

```text
src/app/
  core/
    auth/       Session service, guards, interceptor, auth contracts
    data/       Typed API services and data contracts
  features/     Lazy business pages and feature registry
  layout/       App shell, top bar, side navigation
```

### Authentication and Registration Flow

1. A guest can open the lazy `/register` route from the login page and submit the reactive registration form.
2. `AuthService` calls `POST /register` without changing session state. The API returns a JSON success response after persisting the user and emailing a confirmation link to `GET /confirm-email?token=...`. The SPA navigates to the public `/registration-success` page, which asks the user to click the link and states that it is valid for 24 hours.
3. The confirmation endpoint validates the email token and marks the email as confirmed. Success redirects the browser to the public SPA route `/email-confirmed`; failure redirects to `/email-confirmation-failed`.
4. The email-confirmed page reports success, offers an immediate sign-in link, and redirects to `/login` after a ten-second countdown. The email-confirmation-failed page explains that the link may be invalid or expired and offers a sign-in link without an automatic redirect.
5. A user submits the reactive login form.
6. `AuthService` calls `POST /login` and writes the successful response to `sessionStorage` as `net-worth-tracker.session`.
7. `AuthService` validates both `expiresAt` and the JWT `exp` claim when restoring or using a session.
8. `authGuard` protects the application shell and all child functionality routes; guests are sent to `/login` with a return URL.
9. `guestGuard` sends an authenticated user away from `/login` and `/register` to `/dashboard`.
10. `authInterceptor` adds `Authorization: Bearer <access token>` only to requests beginning with `API_BASE_URL`.
11. An API `401` clears the session and sends the user to login.

Session storage is intentional for this scaffold: closing the browser session signs the user out. There are no refresh tokens or persistent login behavior yet.

### Password Reset Flow

1. The login page links to the public lazy `/forgot-password` route (guarded by `guestGuard`), where the user submits an email address.
2. `AuthService.forgotPassword` calls `POST /forgot-password`. On any `200` the SPA navigates to the public `/forgot-password-sent` page, which states that a link was sent if an account exists and is valid for 1 hour; it never reveals whether the email is registered.
3. The email links to the public `/reset-password?token=...` route (guarded by `guestGuard`). Without a `token` query parameter the page hides the form and offers a link back to `/forgot-password`.
4. The reactive form requires the new password twice; it reuses the shared `CustomValidators.passwordComplexity` and group-level `CustomValidators.passwordsMatch` validators from `src/app/shared/validators/`.
5. `AuthService.resetPassword` calls `POST /reset-password` with `token`, `password`, and `confirmPassword` without changing session state. Success navigates to the public `/password-reset-success` page, which offers a sign-in link and redirects to `/login` after a ten-second countdown. Failure shows an inline error with a link to request a new reset link.

### Feature and Layout Model

`features/functionality.registry.ts` defines every authenticated business feature with:

- `path`
- `label`
- Material icon name
- lazy standalone component loader

`app.routes.ts` derives the protected child routes from that registry. `SideNavigationComponent` receives the same registry and derives the left navigation. This prevents route and navigation drift.

To add a functionality:

1. Create one lazy standalone page component under `src/app/features/<feature-name>/`.
2. Add one typed entry to `functionality.registry.ts` with its path, label, icon, and lazy loader.
3. Add a dedicated typed API service or extend the relevant service only when the feature needs API data.

Do not add a feature directly to the app shell or manually duplicate it in `app.routes.ts` and side navigation.

The app shell follows the product draft: a full-width top bar above a fixed left navigation panel and routed content area. At widths below `760px`, the navigation becomes an overlaid Material drawer.

The lazy `/assets` and `/liabilities` pages share a definition list and editor with archive, restore and separately confirmed permanent deletion. The lazy `/new-entry` page records balances or edits an entry via the `edit` matrix parameter. Its registry guard protects unsaved changes. `/history` lists saved dates, shows individual details, filters by date and definition (including archived items), and links to edit or refill. `/dashboard` shows the latest recorded position in PLN or first-entry guidance.

## UI and Accessibility

- Angular Material is the selected component library.
- Material Icons are loaded globally in `src/styles.scss`. Use named Material icons through `mat-icon`; do not leave icon ligatures unconfigured.
- The root app is only a `router-outlet`; feature content belongs in lazy pages.
- Components use `OnPush`, signals for local state, native Angular control flow, and reactive forms.
- Preserve accessible names for icon-only commands through `aria-label` and tooltips.

## Current Scope and Deliberate Gaps

This is an initial scaffold. The following are intentionally absent or incomplete:

- Server-side registration input validation and stable duplicate-user error responses. Registration persistence, BCrypt password hashing, email confirmation, and the initial `users` migration are present.
- Request-span export, audit logging, and a dedicated logging table; request-log trace correlation is configured through OpenTelemetry and activity scopes.
- Refresh tokens, authorization roles, and production secret management. Password reset is implemented with stateless 1-hour tokens; single-use reset tokens and rate limiting of `/forgot-password` are not.
- Managed production key distribution and rotation; deployment identities and production recipients still require operational configuration to decrypt and materialize secrets before startup.
- Charts, trend reports and configurable reporting currencies. Entry history and dashboard totals use PLN.
- Complete automated test coverage. The SPA has focused authentication and definition management tests, but not all flows are covered.

## GitHub Actions and Merge Protection

Pull requests run four separate jobs from `.github/workflows/dotnet-build.yml`: `Build .NET solution`, `Run .NET unit tests`, `Run .NET integration tests`, and `Build Angular SPA`. The unit and integration jobs depend on a successful backend build and then run in parallel; the SPA build remains independent. The integration job uses Testcontainers with the GitHub-hosted runner's Docker daemon. Keeping builds and test suites in separate jobs makes each result visible as its own pull-request check.

To require this check before merging, create a branch protection rule or repository ruleset for the default branch in GitHub and enable:

- Require a pull request before merging.
- Require status checks to pass before merging, then select `Build .NET solution`, `Run .NET unit tests`, `Run .NET integration tests`, and `Build Angular SPA`.
- Require branches to be up to date before merging.
- Include administrators when bypassing branch rules should not be allowed.

## Validation Commands

Run from the indicated directories:

```bash
cd NetWorthTracker.Api/NetWorthTracker.Api
dotnet build
```

```bash
dotnet run --project NetWorthTracker.Api/NetWorthTracker.UnitTests/NetWorthTracker.UnitTests.csproj --configuration Release --
dotnet run --project NetWorthTracker.Api/NetWorthTracker.IntegrationTests/NetWorthTracker.IntegrationTests/NetWorthTracker.IntegrationTests.csproj --configuration Release --
```

```bash
cd NetWorthTracker.Spa
npm run build
```

For browser validation, start both projects yourself, log in with `test` / `test`, verify the Dashboard summary loads, navigate each sidebar feature, and log out. The API package graph currently reports a transitive `Microsoft.OpenApi` vulnerability advisory; assess and update it separately from product changes.
