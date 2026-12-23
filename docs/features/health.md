# Health

`GET /api/v1/health` tells whether the app is up with its database ready, and which version runs. The deploy script, the CI deploy job, the app itself and the uptime check (every 60 seconds) call it. Requirement: R5.

## Answers

| Status | Body, as a JSON parser reads it | When |
|---|---|---|
| 200 | `{"status":"ok","version":"0.1.0+abc1234"}` | The database file opens and no migration is pending |
| 503 | `{"status":"unavailable","version":"0.1.0+abc1234"}` | The database file is missing, the file is not a SQLite database, or a migration is pending |

```mermaid
flowchart TD
    Request["GET /api/v1/health"] --> Found{"Database file found?"}
    Found -->|no| Down["503 unavailable"]
    Found -->|yes| Read{"Pending migrations?"}
    Read -->|none| Up["200 ok"]
    Read -->|one or more| Down
    Read -->|not a SQLite file| Down
```

Each failed check logs a warning that names the case.

`version` is the app's build version: `VersionPrefix` from `Directory.Build.props`, a `+`, and the first 7 characters of the commit sha (`AppVersion.Of`). The raw JSON writes the `+` as `\u002B`, because System.Text.Json escapes it by default; a JSON parser reads `+`. So a check parses the JSON, for example with `jq -r .version`.

The endpoint needs no login, on purpose: the deploy script, the CI deploy job, the app and the uptime check call it without one.

## Who calls it

| Caller | URL | What it does with the answer |
|---|---|---|
| The deploy script, `deploy/rsipe-com-deploy.sh` | `http://127.0.0.1/api/v1/health` through the socket file, on the server | Checks it after the restart, up to 11 tries 2 s apart, 5 s each. Not healthy: switches back to the previous release and removes the failed one |
| The CI deploy job, `.github/workflows/ci.yml` | `https://rsipe.com/api/v1/health`, through Cloudflare and Apache | Checks that `version` ends in `+` and this commit's 7-character sha |
| The app, `ApiStatus` | `/api/v1/health` | Shows the API version. Anything but a 200 with this JSON marks the app offline: [Connection state](connection.md) |
| Uptime Kuma on the home server | `https://rsipe.com/api/v1/health`, every 60 s | Counts only a 200 with `status` `ok`. After 3 failures in a row it sends "down", and "up" when it is back. See [Logging](logging.md#alerts) |

Each call gives a request span with a span per SQL command, so OpenObserve has the health timings too.

The server and the client share the path and the body type through `RSipe.Lib`, and read and write the JSON with the source-generated `RSipeJsonContext`.

## Files

- `src/RSipe.App/Health/HealthEndpoints.cs`
- `src/RSipe.Lib/Health/HealthResponse.cs`, `src/RSipe.Lib/Health/HealthStatus.cs`
- `src/RSipe.Lib/RSipeJsonContext.cs`, `src/RSipe.Lib/Versioning/AppVersion.cs`
- `tests/RSipe.App.Tests/HealthTests.cs`, `tests/RSipe.Lib.Tests/Versioning/AppVersionTests.cs`
