# Deployment

A merge to `main` builds, tests and ships RSipe to the server. A script there switches to the new release, and back again when it is not healthy. A pull request gets no CI run: before it leaves draft, the chat that made it runs the [checks on the PC](#checks-before-a-merge). A push to `main` that changes only files in `docs/`, Markdown files or `tools/` starts no CI run. The [start-time check](#start-time-check) runs only on demand. rsipe.com [answers only Cloudflare](#only-cloudflare), and a monthly workflow checks that rule's IP ranges. Requirements: R7 (the size check), R8 (the deploy), R9 and R10 (the server side).

This page is an overview. The details are in the comments of [`ci.yml`](../../.github/workflows/ci.yml) and the files in [`deploy/`](../../deploy).

## On GitHub Actions

`ci.yml` has two jobs. It runs on a push to `main`, and on any branch when started by hand (`gh workflow run ci.yml --ref <branch>`). It never runs on a pull request, because each run costs Actions minutes on GitHub Free. A newer run on a branch cancels the older one (`cancel-in-progress`); a run on `main` is never cancelled, because it would skip its deploy. A push that changes only `docs/`, Markdown files or `tools/` starts no run: none of them is a build input (no project, test or script reads `tools/`), so the push builds and deploys nothing new. A push that also changes another file still runs. A run by hand has a `checks` choice: `full` (the default) or `linux`, the [light run](#light-run-or-full-run).

1. **build**, on `main` and on a branch it is started on. First `shellcheck` on every shell script, the Node tests of the client's scripts in `tests/js/` (the runner's own Node and Node's own test runner, so nothing is installed), the tests of the deploy script against fake releases, the [tests of the backup scripts](backups.md#tests) with the runner's own `sqlite3`, a test of the Apache directives in a local Apache, a test of the Cloudflare range check (`deploy/tests/test-check-cloudflare-ips.sh`), and `systemd-analyze verify` on every unit in `deploy/` (`deploy/tests/test-units.sh`). Then it sets up the .NET SDK named in `global.json`, installs the `wasm-tools` workload set of the same version, and restores locked (when the restore fails, one error line names the SDK and the command that regenerates the lock files; see [The .NET SDK](../architecture.md#the-net-sdk)). Then `dotnet format --verify-no-changes`, a Release build, the tests, and the tests of the size check. It then publishes `RSipe.App` for `linux-x64` with `.github/scripts/publish-app.sh` (its own restore for that runtime is locked too, with `-p:RestoreLockedMode=true`), without a .NET runtime of its own, checks that, and checks the download size of `/app` (below). The publish compiles the client's start methods ahead of time with the `wasm-tools` workload; see [partial AOT](../fast-start.md#partial-aot). It builds the EF Core migration bundle from that build (`--no-build`, so no second compile) and runs it once against a new database file. On `main` it packs the release as a tarball, kept for 1 day. A light run (`checks=linux`, on a branch) does only the first part, from `shellcheck` to the systemd units, and skips the Node tests and everything from "Set up .NET" on. The checks share one job, because GitHub rounds each job up to a whole minute.
2. **deploy**, only on `main` and only when the repository variable `DEPLOY_ENABLED` is `true`: sends the tarball to the server over SSH, then checks `https://rsipe.com/api/v1/health` for this commit's version.

The build job has no access to any secret.

## Checks before a merge

Before a pull request leaves draft, the chat that made it runs the build job's checks on the PC, in Git Bash from the repo folder:

```bash
dotnet restore RSipe.slnx --locked-mode
dotnet format RSipe.slnx --verify-no-changes --no-restore
dotnet build RSipe.slnx -c Release --no-restore
dotnet test RSipe.slnx -c Release --no-build
```

Then, for what the PR changes:

- the client's scripts: `node --test tests/js/*.test.mjs`;
- `tools/`: `node --test` in each changed tool folder, and for `tools/chrome-profile.mjs` also `node --test chrome-profile.test.mjs` in `tools/` (`start-time.yml` runs both for `measure-start`);
- a shell script: the `shellcheck` line of `ci.yml`;
- the client or its build: `rm -rf "$TEMP/rsipe-out"`, then the publish and the size check, `RUNTIME_ID=linux-x64 bash .github/scripts/publish-app.sh . "$TEMP/rsipe-out"` (it refuses a folder that is not empty), then `bash .github/scripts/check-download-size.sh "$TEMP/rsipe-out"`; and the start time of `main` and the branch on a phone ([Two builds on a phone](../fast-start.md#how-to-measure));
- `deploy/rsipe-com-ssl.conf`: `bash deploy/tests/check-cloudflare-ips.sh`, which compares its ranges with Cloudflare's lists (the build job runs `deploy/tests/test-check-cloudflare-ips.sh`, the script's own test);
- `deploy/`, `.github/`, or a migration or model change in `src/RSipe.DAL`: one CI run on the branch, started by hand, for the checks that need Linux (the deploy and backup scripts, Apache, the systemd units) and, for a migration or model change, the migration bundle's run. Which run: see below.

A local publish counts about 5 KiB less than CI ([Download size](#download-size)), so a client PR whose local size comes out above 3044 KiB also gets a full CI run on the branch (`gh workflow run ci.yml --ref <branch>`) before it leaves draft: the size the budget checks is then measured before the merge, not after it.

### Light run or full run

| The PR changes | Run on the branch | Command |
|---|---|---|
| `deploy/` (its shell scripts, units, Apache file and tests), with no change in `src/RSipe.DAL` or `.github/` (other changes are checked on the PC) | light: `shellcheck` and the tests of `deploy/`, nothing .NET (about 1 billed minute) | `gh workflow run ci.yml --ref <branch> -f checks=linux` |
| a migration or model in `src/RSipe.DAL` | full: the migration bundle needs the build | `gh workflow run ci.yml --ref <branch>` |
| `.github/` (workflows or scripts, `.github/scripts/*.sh` too: the light run does not run their tests) | full | same |
| `deploy/` and any of the above | full: it includes every light check | same |

A Dependabot PR is never a draft and no chat made it. By what it changes:

- NuGet, .NET SDK or GitHub Actions (workflow files): a full run on its branch, started by hand, before the merge.
- npm, only in `tools/`: no CI run, because nothing in the build reads `tools/`. The chat that merges it runs `npm ci` and `node --test` in each changed tool folder instead (`render-icons` needs Chrome; `record-aot-profile` has no tests).

A NuGet Dependabot PR gets its lock files from Dependabot itself: its restore is not locked, because locked mode is set only in the commands of `ci.yml` and `publish-app.sh`. When its SDK differs from `global.json`, its lock files may need the regeneration of [The .NET SDK](../architecture.md#the-net-sdk).

On `main` a run always does every step, whatever `checks` says, because the deploy job needs the release. The build on `main` runs every check again. When one fails there, the deploy job does not run, so the server keeps the release it has.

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
        Script-->>GH: Failed: rolled back, healthy or not
    end
```

1. The script receives the tarball (at most 300 MB) and unpacks it into `~/app/staging`. It refuses a release that holds a symlink or lacks `RSipe.App` or `efbundle`.
2. When `~/app/data/rsipe.db` exists, it copies it to `~/app/backups/`, and stops when the copy fails. Then it runs the migration bundle through `rsipe-com-migrate.service`, in the same sandbox as the app. When the migration fails, the deploy stops and the live release stays as it is. It keeps the copy only when a migration ran or failed; see [Migrations](../migrations.md#a-copy-before-each-migration).
3. It moves the release to `~/app/releases/`, points the `current` symlink at it and restarts `rsipe-com.service`.
4. It checks the [health](health.md) on the server. When that fails, it points `current` back at the previous release, restarts again and checks the health again. The deploy fails either way, and its message says whether the previous release is healthy. A first deploy has no previous release: it just fails.
5. It keeps the newest 3 releases.

The database file, `~/app/data/rsipe.db`, sits outside the releases. A rollback moves the code back, not the database schema, so every migration must also work with the release before it. The rules for migrations, and how to put a copy back, are in [Migrations](../migrations.md).

## Download size

`.github/scripts/check-download-size.sh` adds up every file under `wwwroot/app/` in the publish output, without `.map` files, each at the size of its `.br` copy where one exists. Above 3050 KiB the build fails ([record 14](../decisions/20261207-start-speed.md#14-may-the-download-budget-go-up-for-the-nutrition-block)). The job summary lists the total and the 10 largest files. It also adds up `wwwroot/scanner/` (the [barcode reader](barcode-scan.md#the-scan-in-the-browser), loaded on demand) the same way, fails above 400 KiB, and fails when `service-worker-assets.js` names the folder, so it can't slip into the first download.

A publish on a Windows PC counts about 5 KiB less than the same commit in CI on Linux (measured 5.1 and 5.5 KiB on 2026-12-21, almost all of it in `dotnet.native.wasm`). The budget fails on the CI number, so a local pass close to the budget can still fail there.

## Start-time check

`.github/workflows/start-time.yml` checks that a pull request does not make a start from the cache slower. It runs only on demand: when a pull request that changes `src/`, `tools/`, the build files or the check's own files gets the label `start-time` (`gh pr edit <number> --add-label start-time`). For another run, remove the label and add it again. A run takes 8 to 11 minutes (the 5 successful runs from 8 to 15 Dec 2026 took 8.2 to 10.7 minutes from start to end), and the comparison on a phone (see [Checks before a merge](#checks-before-a-merge)) measures the start before a PR leaves draft.

1. It checks out the PR's merge commit, and the base (the merge commit's first parent) in a second folder.
2. It publishes both with `.github/scripts/publish-app.sh`, the script the build job uses for the release. Both use the PR's copy of the script, so a change to the script itself is not measured. Each tree gets the SDK and the `wasm-tools` workload set of its own `global.json`, as the build job does, and is published from its own folder, because `dotnet` takes the SDK from the `global.json` of the folder it runs in. So a PR that moves the SDK is compared with a base that still builds with the old one: the base's lock files fail a locked restore with the new SDK. The base is published first, since the PR's workload set replaces the base's when only the patch version differs (one SDK feature band).
3. It builds the PR's migration bundle and runs it once on a new SQLite file. Both builds use that file.
4. `tools/measure-start/compare-start.mjs` runs the builds in the order base, PR, PR, base. Each run starts the build and opens it in Google Chrome with a new profile (made by `tools/chrome-profile.mjs`, which stores Chrome's Windows password answer so a PC does not log a failed sign-in), a Dutch browser language, a 412 x 915 window and a dark colour scheme, so the base and the PR draw the same palette. One visit installs the app, then warm-up starts follow: three in the first run, one in the others. Then it counts 5 starts from the cache, each in a new tab with a 4x CPU slowdown. The number is the app's own start time, from `<html data-start-time>`. The app runs as Production with `Login__Enabled=false`, because Production's login needs the mail settings of `app.env`. So the start screen of a PR build says that sign-in is coming: the check measures a start without a signed-in member.
5. The check fails when the PR's median of 10 starts is more than 10% above the base's. The job summary shows both medians, the change, the largest contentful paint and each run's median.

A red check does not block the merge. Rerun it once to rule out noise. A PR that makes the start slower on purpose says why in its description. A CPU slowdown is not a phone: the check catches more work at start, not effects that only a phone shows.

## Around the app

- The app runs as the systemd service `rsipe-com` on Ubuntu's ASP.NET Core 10 runtime, at `http://127.0.0.1:5082`. Its sandbox can write only to `~/app/data`.
- The unit reads `/etc/rsipe-com/app.env` (root only) when it exists: the place for settings that never go in git. [Logging](logging.md#settings-on-the-server) uses it for OpenObserve's ingestion token (`OTEL_EXPORTER_OTLP_HEADERS`). The [login](login.md#settings) uses it for `Mail__Password` and the other `Mail__*` settings, `Login__AdminEmail` and `Login__AdminName`. [Translations](translations.md#the-provider) and [photo import](photo-import.md#settings) use it for `Mistral__ApiKey`: with no key, the app runs, shows the originals and has no AI import.
- Apache passes rsipe.com on to it (`deploy/rsipe-com-ssl.conf`), behind Cloudflare, and answers [only Cloudflare](#only-cloudflare). When the app is down, Apache serves `deploy/rsipe-fallback.html` (R10).
- OpenObserve runs next to it as the systemd service `openobserve` (`deploy/openobserve.service`), on `127.0.0.1:5090`, and keeps the app's telemetry. The deploy doesn't touch it; see [Logging](logging.md#openobserve-on-the-server).
- The unit files in `deploy/` are installed by hand, once and after each change to them. A deploy changes only the release.
- The DNS, Cloudflare and three redirects are set up outside this repo: rsepi.com (R9) and www.rsipe.com to rsipe.com, and app.rsipe.com to rsipe.com/app/. Each is a 301 that keeps the path and query.
- Every night the home server fetches a checked copy of `rsipe.db` and the recipe photos with its own key, which can only run `deploy/rsipe-com-backup-send.sh`; see [Backups](backups.md). The deploy doesn't touch it.

## Only Cloudflare

rsipe.com is proxied by Cloudflare, so a visitor never connects to the server itself. The SSL website lets in only Cloudflare's IP ranges and the machine's own `127.0.0.1` and `::1`: any other client gets 403 with the plain text "Forbidden". So nobody can reach the app by calling the server's IP. Apache checks the address of the connection (`CONN_REMOTE_ADDR`), not the visitor's, so the rule keeps working now that Apache takes the visitor's address from `CF-Connecting-IP` ([login](login.md#go-live-steps) step 4).

- All Cloudflare customers share these ranges. The rule stops a call straight at the server, not a request sent through another Cloudflare account ([Cloudflare](https://developers.cloudflare.com/fundamentals/security/protect-your-origin-server/)).
- The http website only redirects to https and serves `/.well-known/acme-challenge/`, so certificate renewals don't change.
- `deploy/tests/test-apache.sh` checks that a request from `127.0.0.2` gets 403 on six paths, among them the ACME and fallback paths, with the app up.
- `.github/workflows/cloudflare-ips.yml` runs `deploy/tests/check-cloudflare-ips.sh` at 06:17 UTC on the 1st of each month, and by hand. It fails when the ranges in `deploy/rsipe-com-ssl.conf` differ from [Cloudflare's lists](https://www.cloudflare.com/ips/), and says which to add or remove. Cloudflare adds a range to its lists before it uses it, but gives no lead time ([Cloudflare](https://developers.cloudflare.com/fundamentals/concepts/cloudflare-ip-addresses/)), so a new range can give 403 until the check fails and the file is installed again. The check does not read the server-wide `/etc/apache2/conf-available/cloudflare-remoteip.conf` (not in this repo), so each new range also goes there as a `RemoteIPTrustedProxy` line: without it, Apache keeps Cloudflare's address as the client address for visitors who come through the new range, and the per-client limits of the sign-in and the share links count them together.
- After a change to `deploy/rsipe-com-ssl.conf`, a PR updates the file, and after the merge it is installed on the server by hand, as root, from a copy of `deploy/`. A deploy doesn't install it. The block keeps the file that runs now and puts it back when `apache2ctl configtest` fails, because a broken file in `/etc/apache2/` stops Apache at its next start. Run it as root in the folder that holds the copy:

  ```bash
  if [ "$(hostname)" = "{server}" ]; then
    cp -p /etc/apache2/rsipe-com-ssl.conf /root/rsipe-com-ssl.conf.before &&
    install -o root -g root -m 0644 rsipe-com-ssl.conf /etc/apache2/rsipe-com-ssl.conf &&
    if apache2ctl configtest; then systemctl reload apache2 && echo "installed and reloaded" || echo "FAILED: reload, the new file is in place"
    else install -o root -g root -m 0644 /root/rsipe-com-ssl.conf.before /etc/apache2/rsipe-com-ssl.conf && echo "FAILED: configtest, the old file is back" || echo "FAILED: configtest, and the old file could not be put back from /root/rsipe-com-ssl.conf.before"; fi
  else echo "STOP: not {server}"; fi; echo "--- end"
  ```

  Expected: `Syntax OK` and `installed and reloaded`. Then through Cloudflare `/`, `/app/` and `/api/v1/health` give 200, and `curl --resolve rsipe.com:443:<server IP> https://rsipe.com/api/v1/health` gives 403 and `Forbidden`.
- Before the rsipe.com record at Cloudflare is set to "DNS only" (not proxied), remove the `<Location "/">` block, or every visitor gets 403, and disable the monthly check (`gh workflow disable cloudflare-ips.yml`), which fails without that block.

## Files

- [`.github/workflows/ci.yml`](../../.github/workflows/ci.yml), [`.github/scripts/publish-app.sh`](../../.github/scripts/publish-app.sh), [`.github/scripts/check-download-size.sh`](../../.github/scripts/check-download-size.sh), [`.github/dependabot.yml`](../../.github/dependabot.yml)
- [`.github/workflows/start-time.yml`](../../.github/workflows/start-time.yml), [`tools/measure-start/compare-start.mjs`](../../tools/measure-start/compare-start.mjs), [`tools/chrome-profile.mjs`](../../tools/chrome-profile.mjs)
- [`.github/workflows/cloudflare-ips.yml`](../../.github/workflows/cloudflare-ips.yml), [`deploy/tests/check-cloudflare-ips.sh`](../../deploy/tests/check-cloudflare-ips.sh), [`deploy/tests/test-check-cloudflare-ips.sh`](../../deploy/tests/test-check-cloudflare-ips.sh)
- [`deploy/rsipe-com-deploy.sh`](../../deploy/rsipe-com-deploy.sh), [`deploy/rsipe-com-db-copy.sh`](../../deploy/rsipe-com-db-copy.sh), [`deploy/rsipe-com.service`](../../deploy/rsipe-com.service), [`deploy/rsipe-com-migrate.service`](../../deploy/rsipe-com-migrate.service), [`deploy/sudoers.rsipe-com`](../../deploy/sudoers.rsipe-com)
- [`deploy/rsipe-com-ssl.conf`](../../deploy/rsipe-com-ssl.conf), [`deploy/rsipe-fallback.html`](../../deploy/rsipe-fallback.html)
- [`deploy/openobserve.service`](../../deploy/openobserve.service), [`deploy/openobserve/`](../../deploy/openobserve)
- [`deploy/tests/`](../../deploy/tests), [`.github/scripts/tests/`](../../.github/scripts/tests)
- [`tests/js/`](../../tests/js)
