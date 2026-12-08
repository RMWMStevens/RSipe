# Architecture

RSipe is one ASP.NET Core app that serves three things: a static landing page at `/` that shows how to install the app, the API under `/api`, and the Blazor WebAssembly app under `/app`. On the server it runs behind Apache and Cloudflare, and keeps its data in one SQLite file. Requirement: R1.

## Projects

| Project | What it holds | Runs on |
|---|---|---|
| `RSipe.App` | The ASP.NET Core host: the landing page, the API endpoints, the Development sign-in, the security headers, and the hosting of the client under `/app` | Server |
| `RSipe.Client` | The Blazor WebAssembly PWA: pages, components, layout, banners, `js/app.js` and the service worker | Browser |
| `RSipe.Lib` | Code the server and the client share: the health response, the recipe API's records and rules, scaling and amount formats, name normalizing, the JSON context, the app version, the median, and the app's Dutch and English cultures | Both |
| `RSipe.DAL` | EF Core on SQLite: `RSipeDbContext`, its entities, its migrations and the ingredient seed list | Server |
| `RSipe.App.Tests` | Tests that run the real app in memory, each on its own temporary SQLite file | CI |
| `RSipe.Lib.Tests` | Unit tests of `RSipe.Lib` | CI |

Namespaces match the project names. The arrows below are project references.

```mermaid
flowchart LR
    App[RSipe.App] --> Client[RSipe.Client]
    App --> DAL[RSipe.DAL]
    App --> Lib[RSipe.Lib]
    Client --> Lib
    DAL --> Lib
    AppTests[RSipe.App.Tests] --> App
    LibTests[RSipe.Lib.Tests] --> Lib
```

`tools/` holds two scripts that open the app in Chrome: `record-aot-profile/` records the client's list of start methods for [partial AOT](fast-start.md#partial-aot), and `measure-start/` compares the start time of two builds for the [start-time check](features/deployment.md#start-time-check).

`tests/js/` holds Node tests of the client's scripts, outside any project: CI runs them with Node's own test runner, without installing anything. See [Languages](features/languages.md#tests).

`RSipe.App` references the client so that a publish puts the client's files under `wwwroot/app/`. `RSipe.Lib` holds no server-only code, because it also runs in the browser.

## What calls what

```mermaid
flowchart LR
    subgraph Device
        Client[RSipe.Client in the browser]
        SW[Service worker and its cache]
    end
    subgraph Server
        Apache
        App[RSipe.App on 127.0.0.1:5082]
        DB[(rsipe.db, SQLite)]
        OO[(OpenObserve on 127.0.0.1:5090)]
    end
    Client -->|"/app files"| SW
    SW -->|"install, update, files not cached"| Cloudflare
    Client -->|"/api"| Cloudflare
    Cloudflare --> Apache --> App --> DB
    App -->|"traces, logs, metrics"| OO
```

The service worker serves the app's files from the device. Calls to `/api` always go to the server. See [App start](features/app-start.md). The app sends its telemetry to OpenObserve when the server sets its endpoint; see [Logging](features/logging.md).

## Paths

| Path | Answer | Page |
|---|---|---|
| `/` | The landing page: how to install the app on this device, in Dutch or English | [Landing page](features/landing-page.md) |
| `/app` | A 301 redirect to `/app/` | [App start](features/app-start.md) |
| `/app/...`, a file | The client's file | [App start](features/app-start.md) |
| `/app/...`, not a file | The client's `index.html`, so a deep link such as `/app/start-times` reloads | [App start](features/app-start.md) |
| `/api/v1/client-errors` | POST only: takes an error report from the app | [Logging](features/logging.md#client-error-reports) |
| `/api/v1/health` | The health check | [Health](features/health.md) |
| `/api/v1/recipes`, `/api/v1/ingredients` and below | The recipe API; 401 without a signed-in member | [Recipes](features/recipes.md#api) |
| `/api/v1/dev/sign-in`, `/api/v1/dev/sign-out` | Development and Testing only: the Development sign-in | [Recipes](features/recipes.md#development-sign-in) |
| `/api/...`, anything else | 404 as JSON ProblemDetails | [Security headers](features/security-headers.md) |
| Any other path | A file from `src/RSipe.App/wwwroot/`, or 404 with an empty body | |

## Request pipeline

`src/RSipe.App/Program.cs` sets up the pipeline in this order:

1. `UseForwardedHeaders`: takes the client address and the scheme from `X-Forwarded-For` and `X-Forwarded-Proto`, only when they come from a proxy on loopback (Apache).
2. `UseSecurityHeaders`: adds the [security headers](features/security-headers.md) to every response.
3. `UseApiErrorHandling`: under `/api`, turns errors into JSON ProblemDetails without exception details.
4. `UseLandingPageLanguage`: rewrites `/` to `/index.nl.html` for a browser that prefers Dutch.
5. `UseDefaultFiles`: rewrites `/` to `/index.html`, and redirects `/app` to `/app/`.
6. `UseRouting`.
7. `UseAuthentication`: finds the signed-in member. Only Development and Testing have a scheme, the [Development sign-in](features/recipes.md#development-sign-in); Production has none until login ships.
8. The endpoints: `MapStaticAssets` (the files), `MapClientErrorEndpoint`, `MapHealthEndpoint`, `MapRecipeEndpoints`, `MapDevelopmentSignIn` (Development and Testing only) and `MapClientFallback`.

## Settings

| Setting | Value | What it does |
|---|---|---|
| `ConnectionStrings:RSipe` | Required. Development: `Data Source=rsipe.dev.db`. Server: set by the systemd unit | The SQLite file. Without it the app stops at start, with a message that names the setting |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Server: `http://127.0.0.1:5090/api/default`, set by the systemd unit. Unset elsewhere | Turns on the export to OpenObserve. Not an `http` or `https` URL: the app stops at start, with a message that names the setting |
| `OTEL_EXPORTER_OTLP_HEADERS` | Server: in `/etc/rsipe-com/app.env` | OpenObserve's ingestion token. See [Logging](features/logging.md#settings-on-the-server) |
| `AllowedHosts` | Production: `rsipe.com;www.rsipe.com;127.0.0.1` | A request with another `Host` gets 400 |
| `ASPNETCORE_URLS` | Server: `http://127.0.0.1:5082` | Where the app listens |
| `ASPNETCORE_ENVIRONMENT` | Server: `Production` (systemd unit). Local runs: `Development`; tests: `Testing` | Development and Testing add the Development sign-in |

The app also calls `AddSystemd()`, so systemd knows when it is ready. The limits on requests are in [Security headers](features/security-headers.md#other-protections-in-the-app).

## Database

`RSipe.DAL` registers `RSipeDbContext` on SQLite. The app never migrates the database itself: the migration bundle does that during the deploy (see [Deployment](features/deployment.md)). The first migration, `Initial`, is empty. The second, `AddRecipes`, adds `Users`, `Ingredients`, `Recipes`, `RecipeIngredients` and `Steps`, and inserts the ingredient seed list; see [Recipes](features/recipes.md#data). A migration only adds, because a rollback runs the release before it on the new schema.

Every night the home server fetches a checked copy of `rsipe.db` and keeps 30 days of copies; see [Backups](features/backups.md).

## Build settings

`Directory.Build.props` applies to every project: .NET 10, nullable reference types, warnings as errors, the latest analyzers with all security rules, code style checked in the build, lock files for every dependency (locked restore in CI), and NuGet audit at level low.

The version is `VersionPrefix` from that file plus the commit sha, which the .NET SDK adds. `AppVersion.Of` shortens the sha to 7 characters: `0.1.0+abc1234`.

## Files

- `RSipe.slnx`, `Directory.Build.props`, `Directory.Packages.props`, `global.json`
- `src/RSipe.App/Program.cs`, `src/RSipe.App/Telemetry/TelemetryExtensions.cs`
- `src/RSipe.App/appsettings.json`, `src/RSipe.App/appsettings.Development.json`, `src/RSipe.App/appsettings.Production.json`
- `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/ServiceCollectionExtensions.cs`, `src/RSipe.DAL/Migrations/`
- `src/RSipe.App/Security/DevelopmentSignIn.cs`
- `src/RSipe.Lib/Versioning/AppVersion.cs`
- `tests/RSipe.App.Tests/Support/AppFactory.cs`
