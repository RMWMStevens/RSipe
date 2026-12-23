# Client error reports

The app in the browser reports its errors to the server, so they reach OpenObserve and its alert like server errors. How the server's telemetry and alerts work is in [Logging](logging.md).

## What the app reports

The app reports its errors to `POST /api/v1/client-errors`, and the endpoint logs each report as an `Error` in category `RSipe.ClientErrors`.

| Kind | What | Caught by |
|---|---|---|
| `dotnet` | An unhandled .NET error: the one that shows "Something went wrong". Blazor logs it as `Critical` | `ClientErrorLogger`, a logger that gets only `Critical` logs and hands them to `js/app.js`. A failure the app handles itself, such as a browser that refuses the [offline copies](offline-recipes.md), is also kind `dotnet`, sent by `ClientErrorLogger.ReportHandled` without a Critical log and without the error bar |
| `error` | An uncaught JavaScript error | A `window` `error` listener in `js/app.js` |
| `rejection` | A rejected promise nothing handled | A `window` `unhandledrejection` listener in `js/app.js`. A start where .NET fails to load shows up here: Blazor 10 leaves "Failed to start platform" unhandled |

```mermaid
sequenceDiagram
    participant Page as The app at /app
    participant JS as js/app.js
    participant NET as .NET in the browser
    participant API as POST /api/v1/client-errors
    participant OO as OpenObserve

    Page->>JS: An uncaught error, .NET logs a Critical error, or .NET reports a handled failure
    JS->>JS: Seen this start already, or 10 sent? Then stop
    JS->>NET: DotNet.invokeMethodAsync ClientVersion (at most 1 s)
    NET-->>JS: 0.1.0+abc1234, or nothing when .NET is not running
    JS->>API: kind, message, stack, version, path
    API->>API: Check, cut long fields, log as Error
    API-->>JS: 204
    API->>OO: The log, over OTLP
```

- Each distinct error is reported once per start, and at most 10 per start. A failed send is dropped with a console warning.
- `js/app.js` cuts the message to 1,000, the stack to 8,000 and the path to 300 characters before it sends, so a report of mostly ASCII text, such as a long .NET exception, fits in the 16 KB the endpoint takes. The cuts count characters, so a report with much other text can still get 413, and is lost with a console warning.
- The path is `location.pathname`, without query string or hash. A path with a secret, such as a product's barcode, is logged as its route (`SecretPaths`): `/app/products/{barcode}`.
- Nothing runs for it at start unless an error happens: `js/app.js` only adds two listeners, and a filter keeps every log below `Critical` away from `ClientErrorLogger`. `ReportHandled` runs only when something fails. The version is asked for only when an error is reported.
- An error in the client's `Program.cs` before the host is built shows the error bar, but is not reported: Blazor catches it itself.
- `tests/js/app-errors.test.mjs` runs `js/app.js` in a fake browser in CI and checks the once-per-start rule, the limit of 10, the cuts and the version.

## The error bar

The "Something went wrong" bar (`#blazor-error-ui` in the client's `index.html`) is fixed at the bottom of the window. It is an alert (`role="alert"`), so a screen reader says it. While it shows, `js/app.js` sets `--error-bar` to its height. The page gets that much room under it, focus scrolls clear of it and the bottom bars sit above it, so it covers no control that has the focus (`tests/js/app-error-bar.test.mjs`).

## What the endpoint answers

The checks run in this order. Only valid reports count toward the limits, so junk can't use them up.

| Answer | When |
|---|---|
| 403 | `Sec-Fetch-Site` is there and is not `same-origin`. Browsers send it; a request without it, from an old browser or a script, passes |
| 415 | The body is not `application/json`. A form on another site can't send JSON without a CORS check, which fails |
| 413 | The body is over 16 KB, also one sent in chunks with no length (`RequestBody.ReadWithinAsync` reads at most the limit plus one byte; the photo upload uses it too) |
| 400 | The JSON is not a report: `kind` must be `dotnet`, `error` or `rejection`, and `message` must not be empty |
| 429 | More than 5 reports in a minute from one client address (`RequestLimits`), or more than 20 in the current minute for all senders together |
| 204 | Logged. Fields longer than these are cut: message 1,000, stack 8,000, version 100 and path 300 characters |

The endpoint needs no login: errors before sign-in count too. Every refusal is a JSON ProblemDetails, as everywhere under `/api`. The limit per address keeps one address from using up the shared one, which caps the total that a flood can add. A flood of junk therefore adds at most 28,800 reports a day, of at most 9,400 characters each after the cuts. OpenObserve holds each report's text twice, in the message and in its attributes, and the journal once more.

## Files

- `src/RSipe.App/ClientErrors/ClientErrorEndpoints.cs`, `src/RSipe.App/Hosting/RequestBody.cs`, `src/RSipe.App/Hosting/RequestLimits.cs`, `src/RSipe.App/ClientErrors/ClientErrorReport.cs`, `src/RSipe.App/ClientErrors/ClientErrorJsonContext.cs`, `src/RSipe.App/Telemetry/SecretPaths.cs` (hides a secret in the page)
- `src/RSipe.Client/Services/ClientErrorLogger.cs`, `src/RSipe.Client/Program.cs`, `src/RSipe.Client/wwwroot/js/app.js`
- The error bar: `src/RSipe.Client/wwwroot/index.html`, `src/RSipe.Client/wwwroot/css/editor-fields-and-notices.css`, `navigation.css`, `step-timers-and-cooking-mode.css`
- `tests/RSipe.App.Tests/ClientErrorTests.cs`, `tests/js/app-errors.test.mjs`, `tests/js/app-error-bar.test.mjs`
