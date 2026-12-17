# Architecture

RSipe is one ASP.NET Core app that serves three things: a static landing page at `/` that shows how to install the app, the API under `/api`, and the Blazor WebAssembly app under `/app`. On the server it runs behind Apache and Cloudflare, and keeps its data in one SQLite file, and the recipe photos as files in a folder next to it ([Photos](features/photos.md)). Requirement: R1.

## Projects

| Project | What it holds | Runs on |
|---|---|---|
| `RSipe.App` | The ASP.NET Core host: the landing page, the API endpoints, the login and its sessions, the Development sign-in, the photo files and their endpoints, the security headers, and the hosting of the client under `/app` | Server |
| `RSipe.Client` | The Blazor WebAssembly PWA: pages, components, layout, banners, the step timers, `js/app.js`, `js/step-timers.js`, `js/photo.js`, `js/type-row.js` and the service worker | Browser |
| `RSipe.Lib` | Code the server and the client share: the health response, the recipe API's records and rules, the login API's records and rules, the mail sender's interface, scaling and amount formats, the step timer rules and their stored text, cooking mode's screens, swipe rule and kept places with their stored text, the shopping list and its stored text, the food rules check, the photo check, bundle and paths, random names, name normalizing, the JSON context, the app version, the median, and the app's Dutch and English cultures | Both |
| `RSipe.DAL` | EF Core on SQLite: `RSipeDbContext`, its entities, its migrations and the ingredient seed list | Server |
| `RSipe.Providers.Email` | Sends mail over SMTP with MailKit, for the [login](features/mail.md#mail) | Server |
| `RSipe.Providers.OpenFoodFacts` | Asks Open Food Facts for a box's name, brand, allergens and photo, for the [barcode scan](features/barcode-scan.md#the-server) | Server |
| `RSipe.Providers.Translation` | Translates recipe text between Dutch and English with one call to Mistral's chat API, for the [translations](features/translations.md#the-provider) | Server |
| `RSipe.Providers.WebPush` | Sends Web Push, for the [freezer reminders](features/freezer-reminders.md) | Server |
| `RSipe.App.Tests` | Tests that run the real app in memory, each on its own in-memory SQLite database | CI |
| `RSipe.Lib.Tests` | Unit tests of `RSipe.Lib` | CI |

Namespaces match project names. Arrows are project references.

```mermaid
flowchart LR
    App[RSipe.App] --> Client[RSipe.Client]
    App --> DAL[RSipe.DAL]
    App --> Lib[RSipe.Lib]
    App --> Email[RSipe.Providers.Email]
    Email --> Lib
    App --> Translation[RSipe.Providers.Translation]
    Translation --> Lib
    App --> Off[RSipe.Providers.OpenFoodFacts]
    Off --> Lib
    App --> Push[RSipe.Providers.WebPush]
    Push --> Lib
    Client --> Lib
    DAL --> Lib
    AppTests[RSipe.App.Tests] --> App
    LibTests[RSipe.Lib.Tests] --> Lib
```

`tools/` holds three scripts that open Chrome: `record-aot-profile/` records the client's list of start methods for [partial AOT](fast-start.md#partial-aot), `measure-start/` compares the start time of two builds for the [start-time check](features/deployment.md#start-time-check), and `render-icons/` draws the app icons from the logo SVG (run by hand, never in CI; [Theme](features/theme.md#colours-outside-the-variables)). All three start Chrome through `tools/chrome-profile.mjs`, which gives each new profile the answer to Chrome's Windows password check, so a run does not log a failed sign-in (event 4625). Its test: `node --test chrome-profile.test.mjs` in `tools/`.

`tests/js/` holds Node tests of the client's scripts, outside any project: CI runs them with Node's test runner and installs nothing. The tests of `app.js` share one fake browser, `tests/js/fake-app.mjs`. See [Languages](features/languages.md#tests).

`RSipe.App` references the client so that a publish puts the client's files under `wwwroot/app/`. `RSipe.Lib` holds no server-only code, because it also runs in the browser. A provider project per outside system (`RSipe.Providers.*`) holds the code that talks to it; its interface is in `RSipe.Lib`. The link import (`RSipe.App/Import`) is the exception: it reaches any recipe site, not one outside system.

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
    App -->|"SMTP, login on only"| Migadu
    App -->|"traces, logs, metrics"| OO
    App -->|"reminders"| PS[Push services]
    App -->|"recipe import: one page of a link a member gave"| Sites[Recipe sites]
```

The only call from the server to a site a member names is the [recipe import](features/import.md#the-safe-fetch), which refuses non-public addresses. The service worker serves the app's files from the device. Calls to `/api` always go to the server. See [App start](features/app-start.md). The app sends its telemetry to OpenObserve when the server sets its endpoint; see [Logging](features/logging.md).

## Paths

| Path | Answer | Page |
|---|---|---|
| `/` | The landing page: how to install the app on this device, in Dutch or English | [Landing page](features/landing-page.md) |
| `/app` | A 301 redirect to `/app/` | [App start](features/app-start.md) |
| `/app/...`, a file | The client's file | [App start](features/app-start.md) |
| `/app/...`, not a file | The client's `index.html`, so a deep link such as `/app/start-times` reloads | [App start](features/app-start.md) |
| `/api/v1/client-errors` | POST only: takes an error report from the app | [Logging](features/logging.md#client-error-reports) |
| `/api/v1/health` | The health check | [Health](features/health.md) |
| `/api/v1/recipes`, `/api/v1/ingredients` and below | The recipe API; 401 without a signed-in member | [Recipe API](features/recipe-api.md) |
| `/api/v1/recipes/{id}/share` and below | The recipe's share link; 401 without a signed-in member | [Share links](features/share-links.md#api) |
| `/r/{code}`, `/r/{code}/photo/{name}` and `…/small` | A shared recipe as a light page, and its photos, without an account; GET and HEAD | [Share links](features/share-links.md) |
| `/api/v1/import/link`, `/api/v1/ingredients/grams-per-cup` | The recipe import: read the recipe of a link, and the grams in a cup of an ingredient; 401 without a signed-in member | [Recipe import](features/import.md), [grams per cup](features/import-text.md#grams-per-cup) |
| `/api/v1/me/food-rules` | The caller's food rules: GET and PUT; 401 without a signed-in member | [Food rules](features/food-rules.md#api) |
| `/api/v1/push` and below | Freezer reminders; 401 without a member | [Reminders](features/freezer-reminders.md#the-calls) |
| `/api/v1/swaps` and below | The catalogue's swaps: every member reads; 401 without a member, 403 for a member on a change | [Swaps](features/swaps.md#data-and-api) |
| `/api/v1/auth/code`, `/api/v1/auth/code/{id}`, `/api/v1/auth/verify` | Login on only: ask for a code, ask whether its mail failed, and sign in with it | [Login](features/login.md#api) |
| `/api/v1/auth/sign-out`, `/api/v1/auth/sign-out-everywhere`, `/api/v1/me` | Login on only: the signed-in member; 401 without one | [Login](features/login.md#api) |
| `/api/v1/people` and below | Login on only: the admin's invites and members; 401 without a member, 403 for a member | [Login](features/login.md#api) |
| `/api/v1/dev/sign-in`, `/api/v1/dev/sign-out` | Development and Testing only: the Development sign-in | [Recipe data](features/recipe-data.md#development-sign-in) |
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
7. `UseAuthentication`: finds the signed-in member, from the session cookie or bearer token when the [login](features/login.md#the-switch) is on, or from the [Development sign-in](features/recipe-data.md#development-sign-in) in Development and Testing. Production with the login off has no scheme.
8. The endpoints: `MapStaticAssets` (the files), `MapClientErrorEndpoint`, `MapHealthEndpoint`, `MapRecipeEndpoints`, `MapFoodRulesEndpoints`, `MapSwapEndpoints`, `MapShareEndpoints`, `MapPhotoEndpoints`, `MapImportEndpoints`, `MapPushEndpoints`, `MapLoginEndpoints` (login on only), `MapDevelopmentSignIn` (Development and Testing only) and `MapClientFallback`.

Hosted services: the daily photo sweep (`PhotoSweepService`), the daily view sweep (`RecipeViewSweepService`, [Pins and views](features/pins-and-views.md#how-long-views-are-kept)), the start log (`StartLog`), `FreezerReminderService`, and with the login on, the background runner (`BackgroundWork`), which mails sign-in codes after the answer.

## Settings

| Setting | Value | What it does |
|---|---|---|
| `ConnectionStrings:RSipe` | Required. Development: `Data Source=rsipe.dev.db`. Server: set by the systemd unit | The SQLite file. Without it the app stops at start, with a message that names the setting |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Server: `http://127.0.0.1:5090/api/default`, set by the systemd unit. Unset elsewhere | Turns on the export to OpenObserve. Not an `http` or `https` URL: the app stops at start, with a message that names the setting |
| `OTEL_EXPORTER_OTLP_HEADERS` | Server: in `/etc/rsipe-com/app.env` | OpenObserve's ingestion token. See [Logging](features/logging.md#settings-on-the-server) |
| `Photos:Folder` | Unset: a `photos` folder next to the SQLite file (`~/app/data/photos` on the server) | Where the recipe photos are kept; see [Photos](features/photos.md#storage-and-the-sweep) |
| `AllowedHosts` | Production: `rsipe.com;www.rsipe.com;127.0.0.1` | A request with another `Host` gets 400 |
| `ASPNETCORE_URLS` | Server: `http://127.0.0.1:5082` | Where the app listens |
| `ASPNETCORE_ENVIRONMENT` | Server: `Production` (systemd unit). Local runs: `Development`; tests: `Testing` | Development and Testing add the Development sign-in |
| `Login:Enabled`, `Login:AdminEmail`, `Login:AdminName` | Off unless set. Development and Production: on. Development: `admin@example.com` | The login; see [Login](features/login.md#settings) |
| `Mail:Host`, `Mail:Port`, `Mail:User`, `Mail:Password`, `Mail:From` | Server: `/etc/rsipe-com/app.env`, never in git | SMTP for the login's mails. With the login on outside Development and Testing, the app stops at start when one is missing |

The app also calls `AddSystemd()`, so systemd knows when it is ready. The limits on requests are in [Security headers](features/security-headers.md#other-protections-in-the-app).

## Database

`RSipe.DAL` registers `RSipeDbContext` on SQLite. The app never migrates the database itself: the migration bundle does that during the deploy (see [Deployment](features/deployment.md)). The first migration, `Initial`, is empty. The second, `AddRecipes`, adds `Users`, `Ingredients`, `Recipes`, `RecipeIngredients` and `Steps`, and inserts the ingredient seed list; see [Recipe data](features/recipe-data.md#data). The third, `AddLogin`, adds the account columns of `Users` and the tables `Invites`, `SignInCodes`, `Sessions` and `SentMails`; see [Accounts](features/accounts.md#data). `AddShareLinks` adds the table `ShareLinks`; see [Share links](features/share-links.md#data). `AddVariations` adds the tables `Variations`, `VariationChanges` and `VariationSteps`; see [Variations](features/variations.md). `AddGramsPerCup` adds the nullable column `Ingredients.GramsPerCup` and fills it from a seed file; see [Recipe import: reading text](features/import-text.md#grams-per-cup). `AddContributedVariations` adds the tables `ContributedVariations`, `ContributedVariationChanges` and `ContributedVariationSteps`; see [Contributed variations](features/contributed-variations.md#data). `AddFoodRules` adds the table `FoodRules` and the column `Users.Diet`; see [Food rules](features/food-rules.md#data). `AddRecipePhotos` adds the table `RecipePhotos`; see [Photos](features/photos.md#storage-and-the-sweep). `AddIngredientShortNames` adds the nullable column `Ingredients.ShortNames` and fills it from a seed file; see [Recipe editor](features/recipe-editor.md#short-words). `AddRecipeViewsAndPins` adds the tables `RecipeViews` and `RecipePins`; see [Pins and views](features/pins-and-views.md). A migration only adds, because a rollback runs the release before it on the new schema.

Every night the home server fetches a checked copy of `rsipe.db` and the photos, and keeps 30 days of copies; see [Backups](features/backups.md).

## Build settings

`Directory.Build.props` applies to every project: .NET 10, nullable reference types, warnings as errors, the latest analyzers with all security rules, code style checked in the build, lock files for every dependency (locked restore in CI), and NuGet audit at level low.

`.editorconfig` sets the code style. An `if`, `else` or loop body has braces, unless it is one `return`, `break`, `continue`, `throw` or `yield break` on the line below a one-line condition. The build's IDE0011 cannot tell that exception apart, so `BracesTests` reads every `.cs` and `.razor` file under `src` and `tests` (not `Migrations`) and names the file and line of each other body without braces, when its `if`, `else` or loop statement starts a line. Records 21 and 22 of [Delivery, CI and code standards](decisions/20261206-delivery-and-ci.md#21-braces-after-an-if-add-them-or-change-the-rule).

The version is `VersionPrefix` from `Directory.Build.props` plus the commit sha, which the .NET SDK adds. `AppVersion.Of` shortens the sha to 7 characters: `0.1.0+abc1234`.

### The .NET SDK

`global.json` names one SDK exactly (`sdk.version`, with `rollForward` set to `disable`). Why: the SDK adds three package references by itself: `Microsoft.NET.ILLink.Tasks` in `RSipe.Lib` and `RSipe.Client`, and `Microsoft.NET.Sdk.WebAssembly.Pack` and `Microsoft.AspNetCore.App.Internal.Assets` in `RSipe.Client`. They have the version of the runtime the SDK ships with. When the `wasm-tools` workload is installed, `Microsoft.NET.Sdk.WebAssembly.Pack` takes the runtime version of the workload's packs instead. They are in the lock files, so a restore with another SDK fails locked mode (`NU1004`). Microsoft advises this pin for projects with lock files ([global.json](https://learn.microsoft.com/en-us/dotnet/core/tools/global-json#rollforward)).

- **CI** installs that SDK with `global-json-file` and the `wasm-tools` workload set of the same version (`dotnet workload install wasm-tools --version`, with the SDK's version; the workload decides the runtime packs the client uses). A new .NET release changes nothing in CI. The [start-time check](features/deployment.md#start-time-check) does the same for each tree it compares: the base with the SDK and workload set of the base's `global.json`, the PR with those of the PR's. The base's lock files fit the base's SDK only.
- **A PC** without that SDK stops: `dotnet` says "A compatible .NET SDK was not found", instead of restoring with another SDK and rewriting the lock files. A restore on a PC is not locked. Locked mode is on only in the commands of CI: the "Restore (locked)" step of `ci.yml` and `.github/scripts/publish-app.sh`. It is not set in `Directory.Build.props`, because Dependabot's updater also runs as an Actions job and must be able to change the lock files ([record 17](decisions/20261206-delivery-and-ci.md#17-how-does-ci-lock-the-restore-without-stopping-dependabot)). So a lock file change that comes with other work is not a change to commit: restore again with the pinned SDK, or `git restore` the lock files.
- **Moving to a new SDK.** Dependabot (`dotnet-sdk` in `.github/dependabot.yml`) checks weekly and opens a PR when a new .NET 10 SDK is out. The PR changes `global.json` only. It gets no CI run by itself: start a full one on its branch (`gh workflow run ci.yml --ref {branch}`, not the light run; [Light run or full run](features/deployment.md#light-run-or-full-run)). That run fails at "Restore (locked)" with a message that names the command. Until the PR merges, a PC that updated its SDK cannot build RSipe. To finish the PR:
    1. Install the SDK version in the PR's `global.json`: `winget install --id Microsoft.DotNet.SDK.10 --exact --version {that version}` (an admin prompt; it replaces the older SDK of the same band on that PC). winget can lag behind a release: when it does not have that version yet, try again later. Then check that `dotnet --list-sdks` lists the version. To keep the old SDK for other work until the merge, install the new one into a private folder instead (`dotnet-install.ps1 -Version {that version} -InstallDir {folder} -NoPath`, no admin) and put that folder first in `PATH` and set `DOTNET_ROOT` to it.
    2. Install its workload set in the repo: `dotnet workload install wasm-tools --version "$(dotnet --version)"` (the SDK version from `global.json`, as CI does). Without it a restore stops at `RSipe.Client` with `NETSDK1147`, so a PC with only the new SDK cannot write the lock files. It needs an admin prompt for a machine-wide SDK, and none for a private one.
    3. Run `dotnet restore RSipe.slnx --force-evaluate`.
    4. Check that `git diff` shows only the three SDK-added packages in `src/RSipe.Client/packages.lock.json` and `ILLink.Tasks` in `src/RSipe.Lib/packages.lock.json`, all at the new runtime version. `Microsoft.NET.Sdk.WebAssembly.Pack` must match CI, which installs the same workload set (SDK 10.0.405 with its workload set gave 10.0.16).
    5. Commit the changed `packages.lock.json` files (`RSipe.Lib` and `RSipe.Client`) to the PR, run CI on its branch again, and merge.
- **A restore for another runtime** adds sections to the lock files too: a `win-x64` publish for the start-time measurement adds `net10.0/win-x64`. CI's locked restore fails on such lock files with the same message; the measurement runs from a throwaway worktree, and its lock files are never committed.

## Files

- `RSipe.slnx`, `Directory.Build.props`, `Directory.Packages.props`, `global.json`, `.editorconfig`
- `.github/dependabot.yml`
- `src/RSipe.App/Program.cs`, `src/RSipe.App/Telemetry/TelemetryExtensions.cs`
- `src/RSipe.App/appsettings.json`, `src/RSipe.App/appsettings.Development.json`, `src/RSipe.App/appsettings.Production.json`
- `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/ServiceCollectionExtensions.cs`, `src/RSipe.DAL/Migrations/`
- `src/RSipe.App/Security/DevelopmentSignIn.cs`, `src/RSipe.App/Login/LoginSetup.cs`, `src/RSipe.App/Login/BackgroundWork.cs`
- `src/RSipe.Providers.Email/RSipe.Providers.Email.csproj`, `src/RSipe.Providers.Translation/RSipe.Providers.Translation.csproj`, `src/RSipe.Providers.OpenFoodFacts/RSipe.Providers.OpenFoodFacts.csproj`, `src/RSipe.Providers.WebPush/RSipe.Providers.WebPush.csproj`
- `src/RSipe.Lib/Versioning/AppVersion.cs`
- `tests/RSipe.App.Tests/Support/AppFactory.cs`, `tests/RSipe.App.Tests/BracesTests.cs`
- `tools/chrome-profile.mjs`, `tests/js/fake-app.mjs`
