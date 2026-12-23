# Architecture

RSipe is one ASP.NET Core app that serves three things: a static landing page at `/` that presents the app and shows how to install it, the API under `/api`, and the Blazor WebAssembly app under `/app`. On the server it runs behind Apache and Cloudflare, keeps its data in one SQLite file and the recipe photos in a folder next to it ([Photos](features/photos.md)). Requirement: R1.

## Projects

| Project | What it holds | Runs on |
|---|---|---|
| `RSipe.App` | The ASP.NET Core host: the landing page, the API endpoints, the login and its sessions, the Development sign-in, the photo files and endpoints, the security headers, the client under `/app` | Server |
| `RSipe.Client` | The Blazor WebAssembly PWA: pages, components, layout, banners, the step timers, the scripts under `js/` and the service worker | Browser |
| `RSipe.Lib` | Code the server and the client share, one folder per topic: the API's records, paths and rules; the calculations and texts (scaling, step timers, cooking mode, shopping list, swaps, nutrition, week plan); reading an imported recipe; the food rules and photo checks; the providers' interfaces; the JSON context and the Dutch and English cultures | Both |
| `RSipe.DAL` | EF Core on SQLite: `RSipeDbContext`, its entities, its migrations and the ingredient seed list | Server |
| `RSipe.Providers.Email` | Sends mail over SMTP with MailKit, for the [login](features/mail.md#mail) | Server |
| `RSipe.Providers.Mistral` | The app's one client for Mistral's chat API (the `Mistral` settings): translates recipe text between Dutch and English, for the [translations](features/translations-details.md#the-provider), and reads a recipe from a photo or from pasted text, for the [import](features/import-jobs.md) | Server |
| `RSipe.Providers.OpenFoodFacts` | Asks Open Food Facts for a box's name, brand, allergens and photo, for the [barcode scan](features/barcode-scan.md#the-server) | Server |
| `RSipe.Providers.PrijsProfeet` | A chain's offers from PrijsProfeet, the store logos from Wikimedia Commons, for the [offers](features/offers.md) | Server |
| `RSipe.Providers.WebPush` | Sends Web Push, for the [freezer reminders](features/freezer-reminders.md), the [group invitation notices](features/group-invitation-notices.md), the [join request notices](features/join-requests.md) and the [import](features/import-jobs.md) notices | Server |
| `RSipe.App.Tests` | Tests that run the real app in memory, each on its own in-memory SQLite database | The PC [before a merge](features/deployment.md#checks-before-a-merge), and a [full CI run](features/deployment.md#two-profiles) |
| `RSipe.Lib.Tests` | Unit tests of `RSipe.Lib` | As above |

Namespaces match project names. Arrows are project references.

```mermaid
flowchart LR
    App[RSipe.App] --> Client[RSipe.Client]
    App --> DAL[RSipe.DAL]
    App --> Lib[RSipe.Lib]
    App --> Email[RSipe.Providers.Email]
    Email --> Lib
    App --> Mistral[RSipe.Providers.Mistral]
    Mistral --> Lib
    App --> Off[RSipe.Providers.OpenFoodFacts]
    Off --> Lib
    App --> PP[RSipe.Providers.PrijsProfeet]
    PP --> Lib
    App --> Push[RSipe.Providers.WebPush]
    Push --> Lib
    Client --> Lib
    DAL --> Lib
    AppTests[RSipe.App.Tests] --> App
    LibTests[RSipe.Lib.Tests] --> Lib
```

`tools/` holds four scripts that open Chrome through `tools/chrome-profile.mjs`, which answers Chrome's Windows password check per profile, so a run logs no failed sign-in (event 4625; test: `node --test chrome-profile.test.mjs` in `tools/`): `record-aot-profile/` records the client's start methods for [partial AOT](fast-start.md#partial-aot), `measure-start/` compares two builds for the [start-time check](features/start-time-check.md), `render-icons/` draws the app icons (run by hand, never in CI; [Theme](features/theme.md#colours-outside-the-variables)), and `landing-pictures/` takes the pictures of `/` (run by hand, never in CI; [Landing page](features/landing-page.md#the-pictures)).

`tests/js/` holds Node tests of the client's scripts, outside any project; CI runs them with Node's test runner. The `app.js` tests share one fake browser, `tests/js/fake-app.mjs`. See [Languages](features/languages.md#tests).

`RSipe.App` references the client so a publish puts the client's files under `wwwroot/app/`. `RSipe.Lib` holds no server-only code, because it also runs in the browser. A provider project per outside system (`RSipe.Providers.*`) holds the code that talks to it, its interface in `RSipe.Lib`; the link import (`RSipe.App/Import`) is the exception, reaching any recipe site.

## What calls what

```mermaid
flowchart LR
    subgraph Device
        Client[RSipe.Client in the browser]
        SW[Service worker and its cache]
    end
    subgraph Server
        Apache
        App[RSipe.App on a socket file]
        DB[(rsipe.db, SQLite)]
        OO[(OpenObserve on 127.0.0.1:590)]
    end
    Client -->|"/app files"| SW
    SW -->|"install, update, files not cached"| Cloudflare
    Client -->|"/api"| Cloudflare
    Cloudflare --> Apache --> App --> DB
    App -->|"SMTP, login on only"| Migadu
    App -->|"traces, logs, metrics"| OO
    App -->|"reminders, invitations, imports"| PS[Push services]
    App -->|"recipe import: one page of a link a member gave"| Sites[Recipe sites]
    App -->|"recipe text and photos, key set only"| Mistral[Mistral, EU]
    App -->|"barcode"| OFF[Open Food Facts]
    App -->|"offers, logos"| PP[PrijsProfeet, Wikimedia Commons]
```

The only call from the server to a site a member names is the [recipe import](features/import.md#the-safe-fetch), which refuses non-public addresses. The service worker serves the app's files; calls to `/api` always go to the server. See [App start](features/app-start.md) and [Service worker cache](features/service-worker.md). Telemetry goes to OpenObserve when the server sets its endpoint; see [Logging](features/logging.md).

## Paths

| Path | Answer | Page |
|---|---|---|
| `/` | The landing page: what RSipe is and how to install it, in Dutch or English | [Landing page](features/landing-page.md) |
| `/app` | A 301 redirect to `/app/` | [Service worker cache](features/service-worker.md#on-the-server) |
| `/app/...`, a file | The client's file | [Service worker cache](features/service-worker.md#on-the-server) |
| `/app/...`, not a file | The client's `index.html`, so a deep link such as `/app/start-times` reloads | [Service worker cache](features/service-worker.md#on-the-server) |
| `/api/v1/client-errors` | POST only: takes an error report from the app | [Client error reports](features/client-errors.md) |
| `/api/v1/health` | The health check | [Health](features/health.md) |
| `/api/v1/recipes`, `/api/v1/ingredients` and below | The recipe API; 401 without a member | [Recipe API](features/recipe-api.md) |
| `/api/v1/recipes/{id}/share` and below | The recipe's share link; 401 without a member | [Share links](features/share-links.md#api) |
| `/r/{code}`, `/r/{code}/photo/{name}` and `…/small` | A shared recipe as a light page, and its photos, without an account; GET and HEAD | [Share links](features/share-links.md) |
| `/api/v1/import/link`, `/api/v1/ingredients/grams-per-cup` | The recipe import: read the recipe of a link, and the grams in a cup of an ingredient; 401 without a member | [Recipe import](features/import.md), [grams per cup](features/import-text.md#grams-per-cup) |
| `/api/v1/import/photo`, `/api/v1/import/text`, `/api/v1/import/jobs` and below | The AI import: 1 to 3 photos or a pasted text as one background job (202 with its id), with Mistral; the member's jobs: list, read, remove; 401 without a member, 400 with a reason, 429 over the daily limit | [Import jobs](features/import-jobs.md) |
| `/api/v1/me/food-rules`, `/api/v1/me/checked-food-rules` | The caller's food rules: GET and PUT; the rules a recipe is checked against, those of the others eating too: GET; 401 without a member | [Food rules](features/food-rules-details.md#api) |
| `/api/v1/push` and below | Freezer reminders, notices of invitations, join requests and imports; 401 without a member | [Reminders](features/freezer-reminders.md#the-calls) |
| `/api/v1/swaps` and below | The catalogue's swaps: every member reads; 401 without a member, 403 for a member on a change | [Swaps](features/swaps.md#data-and-api) |
| `/api/v1/admin/ingredients` and below | The admin's ingredient catalogue; 401 without a member, 403 for a member | [Admin ingredients](features/admin-ingredients.md#api) |
| `/api/v1/groups` and below, `/api/v1/members` | The groups, their members and invitations, a group's food rules, the default group, every member's name; 401 without a member | [Groups](features/groups.md#api) |
| `/api/v1/week/meals`, `/api/v1/week/shopping-days` | The week plan's meals and the shopping days; 401 without a member | [Week plan](features/week-plan.md#pages-and-calls) |
| `/api/v1/offers` and below, `/api/v1/recipes/{id}/offers` | The offers page, the store pick, the logos, a recipe's offer block; 401 without a member, 404 while off | [Offers](features/offers.md#the-api) |
| `/api/v1/products/{barcode}` and `…/cooking-time` | A scanned box and its shared cooking time; 401 without a member | [Barcode scan](features/barcode-scan.md#the-server) |
| `/api/v1/auth/code`, `/api/v1/auth/code/{id}`, `/api/v1/auth/verify` | Login on only: ask for a code, ask whether its mail failed, and sign in with it | [Login](features/login.md#api) |
| `/api/v1/auth/sign-out`, `/api/v1/auth/sign-out-everywhere`, `/api/v1/me` | Login on only: the signed-in member; 401 without one | [Login](features/login.md#api) |
| `/api/v1/people` and below | Login on only: the admin's invites and members; 401 without a member, 403 for a member | [Login](features/login.md#api) |
| `/api/v1/dev/sign-in`, `/api/v1/dev/sign-out` | Development and Testing only: the Development sign-in | [Recipe data](features/recipe-data.md#development-sign-in) |
| `/api/...`, anything else | 404 as JSON ProblemDetails | [Security headers](features/security-headers.md) |
| `/third-party-notices` | The licence notices, as plain text | [Licence notices](features/licence-notices.md) |
| Any other path | A file from `src/RSipe.App/wwwroot/`, or 404 with an empty body | |

## Request pipeline

`src/RSipe.App/Program.cs` sets up the pipeline in this order:

1. `UseForwardedHeaders`: takes the client address and the scheme from `X-Forwarded-For` and `X-Forwarded-Proto`, only through the socket (Apache) or from loopback.
2. `UseSecurityHeaders`: adds the [security headers](features/security-headers.md) to every response.
3. `UseErrorHandling`: under `/api`, turns errors into JSON ProblemDetails without exception details. On other paths, a crash answers an empty 500 that keeps the security headers.
4. `UseLandingPageLanguage`: rewrites `/` to `/index.nl.html` for a browser that prefers Dutch.
5. `UseDefaultFiles`: rewrites `/` to `/index.html`, and redirects `/app` to `/app/`.
6. `UseRouting`.
7. `UseAuthentication`: finds the signed-in member, from the session cookie or bearer token when the [login](features/login.md#the-switch) is on, or from the [Development sign-in](features/recipe-data.md#development-sign-in) in Development and Testing; Production with the login off has no scheme.
8. The endpoints: `MapStaticAssets` (the files), `MapClientErrorEndpoint`, `MapHealthEndpoint`, `MapThirdPartyNotices`, `MapRecipeEndpoints`, `MapFoodRulesEndpoints`, `MapSwapEndpoints`, `MapIngredientAdminEndpoints`, `MapGroupEndpoints`, `MapWeekEndpoints`, `MapOffersEndpoints`, `MapPushEndpoints`, `MapShareEndpoints`, `MapPhotoEndpoints`, `MapImportEndpoints`, `MapProductEndpoints`, `MapLoginEndpoints` (login on only), `MapDevelopmentSignIn` (Development and Testing only) and `MapClientFallback`.

Hosted services: the daily photo sweep (`PhotoSweepService`), the daily view sweep (`RecipeViewSweepService`, [Pins and views](features/pins-and-views.md#how-long-views-are-kept)), the daily week meal sweep (`WeekMealSweepService`, [Week plan](features/week-plan.md#data)), the translation sweep (`TranslationSweepService`, [Translations](features/translations.md#how-it-works)), the offers fetch (`OffersFetchService`, [Offers](features/offers.md#the-fetch-r1-r2-r5)), the start log (`StartLog`), `FreezerReminderService`, `InviteNoticeService` ([invitation notices](features/group-invitation-notices.md#the-notification)), the import reads (`ImportJobService`, 3 workers) and their daily sweep (`ImportJobSweepService`, [Import jobs](features/import-jobs.md#how-an-import-job-works)), and with the login on, the background runner (`BackgroundWorkService`), which mails sign-in codes and sends the join request push after the answer, the [join request](features/join-requests.md#telling-the-admin) job (`JoinRequestService`), `AdminRoleSync` ([the admin role](features/login.md#sign-in)) and `MissingMailSettings`, which stops the start with a message that names the missing mail setting.

## Settings

| Setting | Value | What it does |
|---|---|---|
| `ConnectionStrings:RSipe` | Required; Development: `Data Source=rsipe.dev.db`, server: set by the systemd unit | The SQLite file; without it the app stops at start with a message that names the setting |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Server: `http://127.0.0.1:590/api/default`, set by the systemd unit; unset elsewhere | Turns on the export to OpenObserve. A value that is not an `http` or `https` URL stops the app at start, with a message that names the setting |
| `OTEL_EXPORTER_OTLP_HEADERS` | Server: in `/etc/rsipe-com/app.env` | OpenObserve's ingestion token. See [Logging](features/logging.md#settings-on-the-server) |
| `Photos:Folder` | Unset: a `photos` folder next to the SQLite file (`~/app/data/photos` on the server) | Where the recipe photos are kept; [Photos](features/photos-server.md#storage-and-the-sweep) |
| `AllowedHosts` | Production: `rsipe.com;www.rsipe.com;127.0.0.1` | A request with another `Host` gets 400 |
| `ASPNETCORE_URLS` | Server: `http://unix:/run/rsipe-com/app.sock` | Where the app listens: a socket file, no port |
| `ASPNETCORE_ENVIRONMENT` | Server: `Production` (systemd unit); local runs `Development`, tests `Testing` | Development and Testing add the Development sign-in, not in a published build |
| `Login:Enabled`, `Login:AdminEmail`, `Login:AdminName` | Off unless set; Development and Production: on; Development: `admin@example.com` | The login; see [Login](features/login.md#settings) |
| `Mail:Host`, `Mail:Port`, `Mail:User`, `Mail:Password`, `Mail:From` | Server: `/etc/rsipe-com/app.env`, never in git | SMTP for the login's mails; with the login on outside Development and Testing the app stops at start when one is missing (not the port: 465 unless set) |
| `Mistral:ApiKey` | Server: `/etc/rsipe-com/app.env`, never in git | Turns on the translations and the AI import; [Translations details](features/translations-details.md#the-provider) |
| `Translation:DailyCap`, `Translation:SweepMinutes`, `Translation:WakeDelaySeconds` | Unset: 200, 10, 30 | The translation sweep: provider calls per UTC day, minutes between sweeps, the seconds of wait after a save; see [Translations details](features/translations-details.md) |
| `OpenFoodFacts:BaseAddress`, `OpenFoodFacts:ImageHost`, `OpenFoodFacts:TimeoutSeconds` | Unset: `https://world.openfoodfacts.org`, `images.openfoodfacts.org`, 10 | Where the [barcode scan](features/barcode-scan.md#the-server) looks up a box and its photo, and the seconds one call may take |
| `Offers:Enabled`, `Offers:Folder` | Off unless set; Development and Production: on. Folder unset: `offers` next to the SQLite file | The [offers](features/offers.md): the fetch and the routes; the folder holds the snapshot and the logos |
| `PrijsProfeet:BaseAddress`, `PrijsProfeet:TimeoutSeconds` | Unset: `https://www.prijsprofeet.nl`, 40 | The [offers](features/offers.md)' source, and seconds per call |

The app also calls `AddSystemd()`, so systemd knows when it is ready. Request limits: [Security headers](features/security-headers.md#other-protections-in-the-app).

## Database

`RSipe.DAL` registers `RSipeDbContext` on SQLite. The app never migrates the database itself: the migration bundle does that during the deploy ([Deployment](features/deployment.md)). What each migration adds: [Migrations so far](migrations.md#migrations-so-far). A migration only adds, because a rollback runs the release before it on the new schema.

Every night the home server fetches a checked copy of `rsipe.db` and the photos, and keeps 30 days of copies; see [Backups](features/backups.md).

## Build settings

`Directory.Build.props` applies to every project: .NET 10, nullable reference types, warnings as errors, the latest analyzers with all security rules, code style checked in the build, lock files for every dependency (locked restore in CI), NuGet audit at level low.

`RSipe.App` turns on .NET's request delegate generator (`EnableRequestDelegateGenerator`): each endpoint's parameter reading and answer writing is made at build time, not at each start. A publish with a runtime (`-r`, as every release) also precompiles the server's assemblies (`PublishReadyToRun`): machine code next to the normal code, so a fresh start compiles less, at about 20 MB more on disk; a build and the tests do not. The setting has a condition on the runtime, without which the locked restore fails on Windows (NU1004). Never pass it with `-p:`: it would also reach the client project.

`.editorconfig` sets the code style. The build reports its warning rules, except whitespace (indentation, line endings, byte order mark, final newline), the order of the `using` lines, a `this.` that is not needed and `Int32` for `int`. `dotnet format whitespace` reports the first, only the full `dotnet format` the other three ([Checks before a merge](features/deployment.md#checks-before-a-merge)). An `if`, `else` or loop body has braces, unless it is one `return`, `break`, `continue`, `throw` or `yield break` below a one-line condition; the build's IDE0011 cannot tell that apart, so `BracesTests` reads every `.cs` and `.razor` under `src` and `tests` (not `Migrations`) and names each other body without braces. Records 3 and 4 of [Code standards and tests](decisions/20261207-code-standards-and-tests.md#3-braces-after-an-if-add-them-or-change-the-rule).

The version is `VersionPrefix` from `Directory.Build.props` plus the commit sha the .NET SDK adds; `AppVersion.Of` shortens the sha to 7 characters: `0.1.0+abc1234`.

### The .NET SDK

`global.json` pins one SDK exactly, so a restore with another SDK fails the locked restore; [The .NET SDK](dotnet-sdk.md) gives the reason, what CI and a PC do, and the steps to move to a new SDK.

## Files

- `RSipe.slnx`, `Directory.Build.props`, `Directory.Packages.props`, `global.json`, `.editorconfig`
- `.github/dependabot.yml`
- `src/RSipe.App/RSipe.App.csproj`, `src/RSipe.App/Program.cs`, `src/RSipe.App/Telemetry/TelemetryExtensions.cs`
- `src/RSipe.App/appsettings.json`, `src/RSipe.App/appsettings.Development.json`, `src/RSipe.App/appsettings.Production.json`
- `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/ServiceCollectionExtensions.cs`, `src/RSipe.DAL/Migrations/`
- `src/RSipe.App/Security/DevelopmentSignIn.cs`, `src/RSipe.App/Login/LoginSetup.cs`, `src/RSipe.App/Login/BackgroundWork.cs`, `src/RSipe.App/Login/BackgroundWorkService.cs`
- `src/RSipe.Providers.Email/RSipe.Providers.Email.csproj`, `src/RSipe.Providers.Mistral/RSipe.Providers.Mistral.csproj`, `src/RSipe.Providers.OpenFoodFacts/RSipe.Providers.OpenFoodFacts.csproj`, `src/RSipe.Providers.PrijsProfeet/RSipe.Providers.PrijsProfeet.csproj`, `src/RSipe.Providers.WebPush/RSipe.Providers.WebPush.csproj`
- `src/RSipe.App/Offers/`, `src/RSipe.Lib/Offers/`
- `src/RSipe.Lib/Versioning/AppVersion.cs`
- `tests/RSipe.App.Tests/Support/AppFactory.cs`, `tests/RSipe.App.Tests/BracesTests.cs`
- `tools/chrome-profile.mjs`, `tests/js/fake-app.mjs`
