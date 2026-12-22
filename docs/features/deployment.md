# Deployment

A merge to `main` builds and ships RSipe to the server. A script there switches to the new release, and back again when it is not healthy. What CI runs depends on the [profile](#two-profiles); in the fast one a pull request gets no CI run, and before it leaves draft the chat that made it runs the [checks on the PC](#checks-before-a-merge). A push to `main` that changes only files in `docs/`, Markdown files or `tools/` starts no CI run. The [start-time check](start-time-check.md) runs only on demand. rsipe.com [answers only Cloudflare](only-cloudflare.md), and a monthly workflow checks that rule's IP ranges. Requirements: R7 (the size check), R8 (the deploy), R9 and R10 (the server side).

This page is an overview. The details are in the comments of [`ci.yml`](../../.github/workflows/ci.yml) and the files in [`deploy/`](../../deploy).

## On GitHub Actions

`ci.yml` has two jobs. It runs on a push to `main`, on a pull request into `main` (full profile only), and on any branch when started by hand (`gh workflow run ci.yml --ref <branch>`). A newer run on a branch cancels the older one (`cancel-in-progress`). On `main` a newer run never stops a run that has started. A run there can still end without its deploy, and the newer run then deploys both merges: GitHub drops a waiting run when a newer one is queued, and the autopilot (a tool outside this repo that can merge two pull requests right after each other) cancels the first run while it only builds. A push that changes only `docs/`, Markdown files or `tools/` starts no run: none of them is a build input (no project, test or script reads `tools/`), so the push builds and deploys nothing new. The one exception is `THIRD-PARTY-NOTICES.md`, which the server holds ([Licence notices](licence-notices.md)): a change to it runs and deploys. A push that also changes another file still runs. A run by hand has a `checks` choice: `build` (the default), `full` (adds the .NET tests and the format check) or `linux`, the light run: [Which run on a branch](#which-run-on-a-branch).

1. **build**, on `main` and on a branch it is started on. First `shellcheck` on every shell script, the Node tests of the client's scripts in `tests/js/` (the runner's own Node and Node's own test runner, so nothing is installed), the tests of the deploy script against fake releases, the [tests of the backup scripts](backups.md#tests) with the runner's own `sqlite3`, a test of the Apache directives in a local Apache, a test of the Cloudflare range check (`deploy/tests/test-check-cloudflare-ips.sh`), and `systemd-analyze verify` on every unit in `deploy/` (`deploy/tests/test-units.sh`). A push runs these, without the Node tests, only when `deploy/` or `.github/` changed since the last green run of `ci.yml` on `main`, or when that run cannot be found or compared; a run by hand always does. `.github/scripts/linux-checks-needed.sh` decides and says why in the log. Then it sets up the .NET SDK named in `global.json`, installs the `wasm-tools` workload set of the same version, and restores locked (when the restore fails, one error line names the SDK and the command that regenerates the lock files; see [The .NET SDK](../architecture.md#the-net-sdk)). A full run (the full profile, or `checks=full`) then does `dotnet format whitespace --verify-no-changes`, a Release build of the solution and the .NET tests. Any other run builds only `RSipe.App` and what it references, without the WebAssembly link step, which the publish does. After the tests of the size check, it publishes `RSipe.App` for `linux-x64` with `.github/scripts/publish-app.sh` (its own restore for that runtime is locked too, with `-p:RestoreLockedMode=true`), without a .NET runtime of its own, checks that, and checks the download size of `/app` (below; the publish first strips the comments from the client's CSS and JS, see [Download size](#download-size)) and that the published app holds no comment (`strip-comments.mjs --check`, without the SDK's `_framework` scripts, so an SDK update that switches the strip off fails the run). The publish compiles the client's start methods ahead of time with the `wasm-tools` workload; see [partial AOT](../fast-start.md#partial-aot). It builds the EF Core migration bundle from that build (`--no-build`, so no second compile) and runs it once against a new database file. On `main` it packs the release as a tarball, kept for 1 day. A light run (`checks=linux`; on `main` it counts as `build`) does only the first part, from `shellcheck` to the systemd units, without the Node tests. The checks share one job, because GitHub rounds each job up to a whole minute.
2. **deploy**, on the cheaper `ubuntu-slim` runner, only on `main` and only when the repository variable `DEPLOY_ENABLED` is `true`: sends the tarball to the server over SSH, then checks `https://rsipe.com/api/v1/health` for this commit's version. It runs in the environment `production`, to be limited to `main`, with the secrets `DEPLOY_HOST`, `DEPLOY_USER`, `DEPLOY_SSH_KEY`, `DEPLOY_KNOWN_HOSTS` and, for another port than 22, `DEPLOY_PORT`. GitHub hides secrets in the log, and the job also hides the server's IP addresses.

The build job uses no secret. Its own run token may read the list of runs (`actions: read`), for that compare.

### Two profiles

Actions minutes are free only while the repository is public, so CI has two profiles ([record 6](../decisions/20261222-ci-runs.md#6-does-ci-run-everything-once-the-repo-is-public)). The repository variable `CI_PROFILE` (`fast` or `full`) overrides the pick.

| Profile | Picked while the repository is | What runs |
|---|---|---|
| `fast` | private | No run on a pull request. No .NET tests or format check unless started with `checks=full` |
| `full` | public | Every check and test, on a pull request into `main`, a push to `main` and by hand (`checks=linux` on a branch stays light) |

The rest of this section and [Which run on a branch](#which-run-on-a-branch) describe the fast profile.

## Checks before a merge

Before a pull request leaves draft, the chat that made it runs these checks on the PC, in Git Bash from the repo folder. They are the .NET checks of a full CI run:

```bash
dotnet restore RSipe.slnx --locked-mode
dotnet format whitespace RSipe.slnx --verify-no-changes --no-restore
dotnet build RSipe.slnx -c Release --no-restore
dotnet test RSipe.slnx -c Release --no-build
```

The format check looks at whitespace only (indentation, line endings, byte order mark, final newline), and takes a fraction of the time of the full check. The build reports the other style and analyzer rules, except three: the order of the `using` lines, a `this.` that is not needed, and `Int32` instead of `int`. Only the full check reports those, so each maintenance pass (`/rs:maintain`) also runs `dotnet format RSipe.slnx --verify-no-changes --no-restore` and fixes what it reports ([record 10](../decisions/20261207-code-standards-and-tests.md#10-what-does-the-format-check-before-a-merge-look-at)).

In the fast profile a push to `main` and a `build` run skip the .NET tests and the format check, so the `dotnet format` and `dotnet test` lines above are the format and test run before a merge. Only a run by hand with `checks=full` runs both in CI. A push runs every other step the deploy job needs. When a step fails there, the deploy job does not run, so the server keeps the release it has.

Then, for what the PR changes:

- the client's scripts: `node --test tests/js/*.test.mjs`;
- `tools/`: `node --test` in each changed tool folder, and for `tools/chrome-profile.mjs` also `node --test chrome-profile.test.mjs` in `tools/` (`start-time.yml` runs both for `measure-start`);
- a shell script: the `shellcheck` line of `ci.yml`;
- the client or its build: `rm -rf "$TEMP/rsipe-out"`, then the publish and the size check, `RUNTIME_ID=linux-x64 bash .github/scripts/publish-app.sh . "$TEMP/rsipe-out"` (it refuses a folder that is not empty; the publish needs Node on `PATH`), then `bash .github/scripts/check-download-size.sh "$TEMP/rsipe-out"`; and the start time of `main` and the branch on a phone ([Two builds on a phone](../fast-start.md#how-to-measure));
- `deploy/rsipe-com-ssl.conf`: `bash deploy/tests/check-cloudflare-ips.sh`, which compares its ranges with Cloudflare's lists (the build job runs `deploy/tests/test-check-cloudflare-ips.sh`, the script's own test);
- `deploy/`, `.github/`, or a migration or model change in `src/RSipe.DAL`: one CI run on the branch, started by hand, for the checks that need Linux (the deploy and backup scripts, Apache, the systemd units) and, for a migration or model change, the migration bundle's run. Which run: see below.

A client PR whose local size comes out above 3143 KiB also gets a `build` run on the branch (`gh workflow run ci.yml --ref <branch>`) before it leaves draft: the size the budget checks is then measured before the merge, not after it ([Download size](#download-size)). The trigger is 3143 KiB because the gap was up to 5.7 KiB, and the folder the publish runs in moves the size up to 1.3 KiB.

### Which run on a branch

| The PR changes | Run on the branch | Command |
|---|---|---|
| `deploy/` (its shell scripts, units, Apache file and tests), with no change in `src/RSipe.DAL` or `.github/` (other changes are checked on the PC) | `linux`: `shellcheck` and the tests of `deploy/`, nothing .NET (about 1 billed minute) | `gh workflow run ci.yml --ref <branch> -f checks=linux` |
| a migration or model in `src/RSipe.DAL` | `build`: the migration bundle needs the build | `gh workflow run ci.yml --ref <branch>` |
| `.github/` (workflows or scripts, `.github/scripts/*.sh` too: the `linux` run does not run all their tests) | `build` | same |
| the format, solution build or test step of `ci.yml` | `full`: no other run has them | `gh workflow run ci.yml --ref <branch> -f checks=full` |
| `deploy/` and any of the above | the run of the row above that fits: each includes the `linux` checks | |

A Dependabot PR is never a draft and no chat made it. By what it changes:

- NuGet, .NET SDK or GitHub Actions (workflow files): a `build` run on its branch, started by hand, and the `dotnet format` and `dotnet test` of the checks above on the PC, before the merge.
- npm, only in `tools/`: no CI run, because nothing in the build reads `tools/`. The chat that merges it runs `npm ci` and `node --test` in each changed tool folder instead (`render-icons` needs Chrome; `record-aot-profile` and `landing-pictures` have no tests).

A NuGet Dependabot PR gets its lock files from Dependabot itself: its restore is not locked, because locked mode is set only in the commands of `ci.yml` and `publish-app.sh`. When its SDK differs from `global.json`, its lock files may need the regeneration of [The .NET SDK](../architecture.md#the-net-sdk).

Dependabot can miss the lock files of projects that get the package only through a project reference ([dependabot-core 13950](https://github.com/dependabot/dependabot-core/issues/13950)). Then `dotnet restore RSipe.slnx --locked-mode` fails with `NU1004`. In that case, make an own branch with the PR's version change, run `dotnet restore RSipe.slnx` with the SDK of `global.json`, and commit the changed lock files with it.

## On the server

The deploy key can run one command: `deploy/rsipe-com-deploy.sh`, with a release id and the tarball on stdin.

```mermaid
sequenceDiagram
    participant GH as GitHub Actions
    participant Script as rsipe-com-deploy
    participant Migrate as rsipe-com-migrate.service
    participant App as rsipe-com.service
    participant Site as rsipe.com

    GH->>Script: ssh "deploy {release id}", with the tarball
    Script->>Script: Lock ~/app/deploy.lock (another deploy runs: stop, nothing changes)
    Script->>Script: Unpack into ~/app/staging and check it
    Script->>Script: Copy rsipe.db to ~/app/backups/ (failed: stop, the live release stays)
    Script->>Migrate: systemctl start, runs efbundle
    Migrate-->>Script: Done (failed: stop, the live release stays)
    Script->>Script: Keep the copy only when a migration ran
    Script->>Script: Move to ~/app/releases/, point current at it
    Script->>App: systemctl restart
    Script->>App: GET /api/v1/health on 127.0.0.1:5082
    alt Healthy
        App-->>Script: 200
        Script-->>GH: Live
        GH->>Site: GET /api/v1/health through Cloudflare
        Site-->>GH: The version ends in this commit's sha
    else Not healthy
        Script->>Script: Point current back at the previous release
        Script->>App: systemctl restart
        Script->>App: GET /api/v1/health on 127.0.0.1:5082
        Script->>Script: Remove the failed release
        Script-->>GH: Failed: rolled back, healthy or not
    end
```

1. Only one deploy runs at a time: the script locks `~/app/deploy.lock`, and a second one stops with "another deploy is running" and changes nothing. The script receives the tarball (at most 300 MB, within 15 minutes) and unpacks it into `~/app/staging`. It refuses a release that holds a symlink or lacks `RSipe.App` or `efbundle`.
2. When `~/app/data/rsipe.db` exists, it copies it to `~/app/backups/`, and stops when the copy fails. Then it runs the migration bundle through `rsipe-com-migrate.service`, in the same sandbox as the app. When the migration fails, the deploy stops and the live release stays as it is. It keeps the copy only when a migration ran or failed; see [Migrations](../migrations.md#a-copy-before-each-migration).
3. It moves the release to `~/app/releases/`, points the `current` symlink at it and restarts `rsipe-com.service`.
4. It checks the [health](health.md) on the server. When that fails, it points `current` back at the previous release, restarts, checks the health again and removes the failed release; its logs stay in the journal. The deploy fails either way, and its message says whether the previous release is healthy. A first deploy has no previous release: it just fails, and the release stays.
5. It keeps the newest 3 releases.

When the GitHub job stops (cancelled or timed out) after the upload, the script carries on: the release goes live when healthy, else it rolls back. GitHub can then show "cancelled" while the release is live. The script ignores the signal of a closed connection (`SIGPIPE`), and a message that can't be written doesn't end it.

The database file, `~/app/data/rsipe.db`, sits outside the releases. A rollback moves the code back, not the database schema, so every migration must also work with the release before it. The rules for migrations, and how to put a copy back, are in [Migrations](../migrations.md).

## Download size

`.github/scripts/check-download-size.sh` adds up every file under `wwwroot/app/` in the publish output, without `.map` files, each at the size of its `.br` copy where one exists. Above 3150 KiB the build fails ([record 19](../decisions/20261207-start-speed.md#19-may-the-download-budget-go-up-for-offline-edits)). The job summary lists the total and the 10 largest files. It also adds up `wwwroot/scanner/` (the [barcode reader](barcode-scan.md#the-scan-in-the-browser), loaded on demand) the same way, fails above 400 KiB, and fails when `service-worker-assets.js` names the folder, so it can't slip into the first download.

The publish ships the client's CSS and JS without their comments ([record 15](../decisions/20261207-start-speed.md#15-how-do-the-clients-css-and-js-ship-without-their-comments)). `.github/scripts/strip-comments.mjs` strips them, run from a target in `RSipe.Client.csproj` that runs only in a Release publish. The publish then uses the stripped copies from `obj/strip-comments/`, so the `.br` and `.gz` copies, the fingerprints and the hashes in `service-worker-assets.js` all come from the stripped files, and the published `service-worker.js` is the stripped `service-worker.published.js`. The source files stay untouched: a build, the tests and Development keep the readable files and need no Node. Comments that must stay do (`/*!`, `@license`, `@preserve`, `sourceMappingURL` lines), and so does the SDK's own `/* Manifest version: */` stamp on the published `service-worker.js`. The runtime scripts under `_framework/` come from the .NET packs and keep their comments. Measured 2026-12-21, local publishes of `main` and the branch from one folder: 3040.6 against 3013.6 KiB, 27.0 KiB less.

The client ships without .NET's culture and time zone data ([Languages](languages.md#days-without-time-zone-data)); without the time zone data the download is 71.5 KiB smaller (local `linux-x64` publishes on 2026-12-22: 3094.8 against 3023.3 KiB). The server's assemblies are [precompiled](../architecture.md#build-settings): the publish folder goes from 48.9 to 70.3 MB and its `tar.gz` from 21.3 to 30.3 MiB (same publishes).

A publish on a Windows PC counts about 5 KiB less than the same commit in CI on Linux (measured 5.1 to 5.7 KiB on 2026-12-21, almost all of it in `dotnet.native.wasm`). The budget fails on the CI number, so a local pass close to the budget can still fail there.

## Around the app

- The app runs as the systemd service `rsipe-com` on Ubuntu's ASP.NET Core 10 runtime, at `http://127.0.0.1:5082`. Its sandbox can write only to `~/app/data`.
- The unit reads `/etc/rsipe-com/app.env` (root only) when it exists: the place for settings that never go in git. [Logging](logging.md#settings-on-the-server) uses it for OpenObserve's ingestion token (`OTEL_EXPORTER_OTLP_HEADERS`). The [login](login.md#settings) uses it for `Mail__Password` and the other `Mail__*` settings, `Login__AdminEmail` and `Login__AdminName`. [Translations](translations-details.md#the-provider) and [photo import](photo-import-reader.md#settings) use it for `Mistral__ApiKey`: with no key, the app runs, shows the originals and has no AI import.
- Apache passes rsipe.com on to it (`deploy/rsipe-com-ssl.conf`), behind Cloudflare, and answers [only Cloudflare](only-cloudflare.md). When the app is down, Apache serves `deploy/rsipe-fallback.html` (R10).
- OpenObserve runs next to it as the systemd service `openobserve` (`deploy/openobserve.service`), on `127.0.0.1:5090`, and keeps the app's telemetry. The deploy doesn't touch it; see [Logging](logging.md#openobserve-on-the-server).
- The unit files in `deploy/` are installed by hand, once and after each change to them. A deploy changes only the release.
- The DNS, Cloudflare and three redirects are set up outside this repo: rsepi.com (R9) and www.rsipe.com to rsipe.com, and app.rsipe.com to rsipe.com/app/. Each is a 301 that keeps the path and query.
- Every night the home server fetches a checked copy of `rsipe.db` and the recipe photos with its own key, which can only run `deploy/rsipe-com-backup-send.sh`; see [Backups](backups.md). The deploy doesn't touch it.

## Only Cloudflare

Apache lets in only Cloudflare's IP ranges and the machine itself, so nobody reaches the app by the server's IP, and a monthly check watches the ranges. The rule, the check and how to install the file: [Only Cloudflare](only-cloudflare.md).

## Files

- [`.github/workflows/ci.yml`](../../.github/workflows/ci.yml), [`.github/scripts/publish-app.sh`](../../.github/scripts/publish-app.sh), [`.github/scripts/check-download-size.sh`](../../.github/scripts/check-download-size.sh), [`.github/scripts/strip-comments.mjs`](../../.github/scripts/strip-comments.mjs), [`.github/scripts/linux-checks-needed.sh`](../../.github/scripts/linux-checks-needed.sh), [`.github/dependabot.yml`](../../.github/dependabot.yml)
- The files of the Cloudflare rule and its check are in [Only Cloudflare](only-cloudflare.md#files)
- [`deploy/rsipe-com-deploy.sh`](../../deploy/rsipe-com-deploy.sh), [`deploy/rsipe-com-db-copy.sh`](../../deploy/rsipe-com-db-copy.sh), [`deploy/rsipe-com.service`](../../deploy/rsipe-com.service), [`deploy/rsipe-com-migrate.service`](../../deploy/rsipe-com-migrate.service), [`deploy/sudoers.rsipe-com`](../../deploy/sudoers.rsipe-com)
- [`deploy/rsipe-com-ssl.conf`](../../deploy/rsipe-com-ssl.conf), [`deploy/rsipe-fallback.html`](../../deploy/rsipe-fallback.html)
- [`deploy/openobserve.service`](../../deploy/openobserve.service), [`deploy/openobserve/`](../../deploy/openobserve)
- [`deploy/tests/`](../../deploy/tests), [`.github/scripts/tests/`](../../.github/scripts/tests)
- [`tests/js/`](../../tests/js)
