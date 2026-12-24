# Logging

RSipe tells Roel when it breaks. The server sends its requests, database queries, logs and metrics to OpenObserve on the same server, the app in the browser reports its errors to the server, and a check at home calls the health endpoint every minute. New errors, no data, and "down" or "up again" reach Roel's phone as a push through ntfy. Requirements: R1 to R15 of the logging feature, in the project notes.

```mermaid
flowchart LR
    subgraph Device["Phone or PC"]
        Browser["The app at /app"]
    end
    subgraph Server["VPS"]
        App["RSipe.App"]
        OO[("OpenObserve on 127.0.0.1:590")]
        Journal[("systemd journal")]
    end
    subgraph Home["Home server"]
        Kuma["Uptime Kuma"]
    end
    Ntfy["ntfy.sh"]
    Push["Roel's phone, ntfy app"]
    Browser -->|"POST /api/v1/client-errors"| App
    App -->|"OTLP over HTTP: traces, logs, metrics"| OO
    App -->|"console logs"| Journal
    OO -->|"alerts: new errors, no data"| Ntfy
    Kuma -->|"GET /api/v1/health every 60 s"| App
    Kuma -->|"down, up again"| Ntfy
    Ntfy --> Push
```

## Server telemetry

`AddRSipeTelemetry` in `Program.cs` sets up OpenTelemetry, the vendor-neutral standard for traces, logs and metrics. It exports only when the setting `OTEL_EXPORTER_OTLP_ENDPOINT` is set. Without it, as in local runs, tests and CI, the app exports nothing. Console logging to the journal stays as it is, so the logs survive when OpenObserve is down or not installed.

| What | Where it comes from | What it holds |
|---|---|---|
| A span per request | `OpenTelemetry.Instrumentation.AspNetCore` | Method, route template, path, status code, duration, user agent. A 5xx marks the span as failed |
| A span per SQL command | `OpenTelemetry.Instrumentation.EntityFrameworkCore`, a beta package | The SQL text and duration, never the parameter values |
| Logs | The app's `ILogger` calls, at the levels in `appsettings.json` | The message, each placeholder value as an attribute, the trace id of the request, and an exception's type and stack |
| A span per link import | `RSipe.Import` (`LinkImporter`) | `url.scheme` and `server.address` only, never the path or the query |
| Request metrics | ASP.NET Core's own meters | `http.server.request.duration` per route, method and status code: rate, errors and duration |
| Runtime metrics | .NET's built-in `System.Runtime` meter | Memory, CPU, garbage collection and thread pool, every 60 s |
| The start log | `StartLog` | `RSipe {Version} started`, once the app listens, with the version `GET /api/v1/health` returns |

Every span, log and metric carries `service.name` `rsipe` and the app version.

An unhandled server exception gives an `Error` log with its type and stack, from ASP.NET Core's exception handler. Its request span gets status error with `error.type` `500`; the log and the span share the trace id.

The exporter sends in batches on its own thread, so a slow or stopped OpenObserve never holds up a request: what it can't send, it drops.

The OpenTelemetry packages stay on 1.20 (`Directory.Packages.props`, and an ignore rule in `.github/dependabot.yml`): from 1.21 on .NET 10 they need `System.Diagnostics.DiagnosticSource` 11, which the app would then load instead of the runtime's own copy, so Ubuntu's .NET patches would miss it. On .NET 11 and later the packages have no such need, so moving the app off .NET 10 lifts the hold.

### Settings on the server

| Setting | Where | Value |
|---|---|---|
| `OTEL_EXPORTER_OTLP_ENDPOINT` | `deploy/rsipe-com.service` | `http://127.0.0.1:590/api/default`. The exporter adds `/v1/traces`, `/v1/logs` and `/v1/metrics`, over HTTP with protobuf |
| `OTEL_EXPORTER_OTLP_HEADERS` | `/etc/rsipe-com/app.env`, root only | `Authorization=Basic%20{base64 of email:token}`, with OpenObserve's ingestion token, which can only send data |

A value of `OTEL_EXPORTER_OTLP_ENDPOINT` that is not an `http` or `https` URL stops the app at start, with a message that names the setting.

The exporter reports its own failures only to an `EventSource` (`OpenTelemetry-Exporter-OpenTelemetryProtocol`), not to the journal. So a refused token stops the telemetry without a line anywhere; the [no-data alert](#alerts) then sends a push. An OpenObserve that is down runs no alerts at all; the uptime check still watches the app itself.

## What is never sent

- Query string values: the span shows `?token=Redacted`.
- Request and response bodies, cookies, the `Authorization` header and other headers.
- The client address.
- SQL parameter values. Only the experimental variable `OTEL_DOTNET_EXPERIMENTAL_EFCORE_ENABLE_TRACE_DB_QUERY_PARAMETERS` would add them, and nothing sets it.

A [share link's](share-links.md#logs-and-traces) code is a secret too. The share logs name the recipe id and never the code, and the span of a request to `/r/{code}` gets the tag `url.path` set to `/r/{code}`, so the code is not in the trace. A photo's name is secret too: it is the only guard of a draft's photo. The span of a member's photo request (`/api/v1/recipes/{id}/photos/{name}`, with `/small`) gets `url.path` set to that route, and a photo on the shared page to `/r/{code}/photo/{name}`. A scanned barcode says what a member cooks, so the spans of `/api/v1/products/{barcode}` (and `/cooking-time`) and of the page `/app/products/{barcode}` show the route too ([Barcode scan](barcode-scan.md#the-server)). The paths are in `SecretPaths`; `SecretPathsTests` checks the paths, `TelemetryTests` and `ShareLogTests` check the spans. The same holds for the request id in `GET /api/v1/auth/code/{id}` (the [sign-in](login.md#logging) mail check): its span gets `url.path` `/api/v1/auth/code/{id}`. Apache's own access log holds the full path (a scanned barcode too). It also holds the query string, so the search text of a search (start screen or Find page) and `fits=1` ([record 8 of Logging and monitoring](../decisions/20261207-logging-and-monitoring.md#8-may-apaches-access-log-for-rsipecom-keep-the-query-string)). It keeps the "Who's eating" pick of `GET /api/v1/recipes/{id}/cooked` too, which can name user ids next to a recipe id ([record 7 of Cooked meals](../decisions/20261222-cooked-meals.md#7-may-apaches-access-log-hold-the-cooked-pick)).

`TelemetryTests` checks the query string, the cookie, the `Authorization` header, the client address and the SQL parameter values, and that the span of `GET /api/v1/auth/code/{id}` shows the route in place of the request id. Bodies and other headers are left out by the ASP.NET Core instrumentation's defaults, which the app doesn't change.

Every placeholder value of a log message is sent, so every log call follows this rule: **never log login codes, tokens, email addresses (log the user's id instead), allergies or photos.** The one exception is the login's Development mail sender, which writes the whole mail to the log: it runs only in Development and Testing, which export nothing (see [Login](login.md#logging)). The SMTP sender also logs the mail server's own IP addresses, which are public and belong to no person (see [Login mail](mail.md)). A client error report can quote what a user typed, and the rule above cannot prevent that. The cuts (message 1,000 and stack 8,000 characters) only limit how much of it reaches the logs.

The [photo](photos.md#security-and-privacy) logs (category `RSipe.App.Photos`) name the recipe's id and the action, and for a refusal the broken rule. They never hold a photo's name, its bytes or a share code; `PhotoUploadApiTests` and `SharePhotoTests` check the lines.

## Client error reports

The kinds, the limits and what the endpoint answers are in [Client error reports](client-errors.md).

## Alerts

| Alert | From | When | Message |
|---|---|---|---|
| New errors | OpenObserve's alert `rsipe-errors` | Every 5 minutes it counts the `Error` and `Critical` logs (`severity_number >= 17`) of the last 5 minutes. At 1 or more it sends, then stays quiet for 60 minutes | "RSipe: new errors (3) in the last 5 minutes." |
| No data | OpenObserve's alert `rsipe-no-data` | Every 5 minutes it counts the traces of `rsipe` in the last 15 minutes. At 0 it sends, then stays quiet for 60 minutes. Uptime Kuma's health call makes a trace every minute, so 0 means a broken token or export, a stopped app, or a stopped Uptime Kuma | "RSipe: no data in OpenObserve for 15 minutes." |
| Down, up again | Uptime Kuma on the home server | It calls `https://rsipe.com/api/v1/health` every 60 s. Only a 200 with `status` `ok` counts. After 3 failed checks in a row it is down | Kuma's own "down" and "up" messages |

All go to the same topic on ntfy.sh, which Roel's phone follows in the ntfy app. Topics on ntfy.sh are public, so the topic has a long random name and the messages hold no data from the logs. No alert goes by mail: the mail account allows 20 outgoing mails a day in total.

A deploy restarts the app in a few seconds, so it gives no "down". Uptime Kuma runs at home because nothing on the server can report that the server itself is down.

## OpenObserve on the server

OpenObserve runs as its own service, `deploy/openobserve.service`, next to the app:

- It listens on `127.0.0.1` only: HTTP on 590 and gRPC on 591. Ports under 1024 can only be taken with the right `CAP_NET_BIND_SERVICE`, which its unit gives it and no other one, so no other user on the server can take them while it is down.
- `MemoryMax=768M`. OpenObserve sizes its memory budgets from that limit, so the two biggest are fixed at their size under a 512M limit: 128 MiB for data waiting to be written (`ZO_MEM_TABLE_MAX_SIZE`) and 192 MiB for searches (`ZO_MEMORY_CACHE_DATAFUSION_MAX_SIZE`). The rest is headroom for its own memory, which grew about 6 MiB a day at 512M (2026-12-11 to 2026-12-18).
- It keeps 30 days of data.
- It sends nothing out: no heartbeat to its makers (`ZO_TELEMETRY=false`), no GeoIP download and no AI model prices from GitHub. Its Synthetics and Profiling modules are off.
- systemd makes its user (`DynamicUser`) and its data folder, `/var/lib/openobserve`. The admin login sits in `/etc/openobserve/root.env`, readable by root only.
- It is a single binary that Ubuntu doesn't update. Updates are a step by hand. After an update, change the `OpenObserve version:` line in `deploy/openobserve.service`: the [monthly advisory check](deployment.md#around-the-app) reads it.

`deploy/openobserve/` holds what is made in OpenObserve after the install: the two alerts (`error-alert.json`, `no-data-alert.json`), their messages (`ntfy-template.json`, `ntfy-no-data-template.json`) and the dashboard (`dashboard.json`). The destination, with the ntfy topic, is made on the server only, so the topic stays out of the repo. Name it `ntfy` and give it the template `rsipe-ntfy`: the error alert names no template, so it uses the destination's, and the no-data alert sets its own (`rsipe-ntfy-no-data`).

### Opening OpenObserve

Open an SSH tunnel to the server, then `http://localhost:5090` in a browser:

```sh
ssh -N -L 5090:127.0.0.1:590 {user}@{server}
```

### The dashboard

`deploy/openobserve/dashboard.json`, under **Dashboards → Import**, shows the requests a minute, the share of 5xx answers, the median and 95th percentile duration per route, the memory and the CPU. Its panels are PromQL queries on the metrics.

## Adding telemetry to a feature

- An event worth counting is a log line with placeholders, for example `logger.LogInformation("Login code sent to user {UserId}", user.Id)`. The rule above applies.
- An `HttpClient` call to a fixed address can get a span with `.AddSource("System.Net.Http")` in the tracing in `TelemetryExtensions.cs`: .NET fills that source itself. It is not added, so the calls to Mistral and Open Food Facts have no span. A call to an address a user typed does not use that source, because its span holds the whole address, query included. A call to a fixed host whose path or query holds a secret does not either, unless its `url.full` is redacted first: the Open Food Facts client puts the barcode in its path (`/api/v2/product/{barcode}.json`), so that source would write the barcode to the trace ([Barcode scan](barcode-scan.md#the-server)). The [recipe import](import.md#logging-and-telemetry) makes its own span with the scheme and the host only.
- A new route shows up in the dashboard's per-route panels by itself.

## Files

- `src/RSipe.App/Telemetry/TelemetryExtensions.cs`, `src/RSipe.App/Telemetry/StartLog.cs`, `src/RSipe.App/Telemetry/SecretPaths.cs`
- The client error reports have their own files, listed in [Client error reports](client-errors.md#files).
- `src/RSipe.App/Health/HealthEndpoints.cs` (its `Version` is the version `StartLog` logs and the telemetry reports)
- `src/RSipe.App/Program.cs`, `Directory.Packages.props`, `.github/dependabot.yml` (the OpenTelemetry hold)
- `deploy/rsipe-com.service`, `deploy/openobserve.service`, `deploy/openobserve/`, `deploy/tests/test-units.sh`, `deploy/tests/test-service.sh`
- `tests/RSipe.App.Tests/TelemetryTests.cs`, `tests/RSipe.App.Tests/SecretPathsTests.cs`, `tests/RSipe.App.Tests/ShareLogTests.cs`, `tests/RSipe.App.Tests/Support/TelemetryCapture.cs`, `tests/RSipe.App.Tests/Support/LockedList.cs`
