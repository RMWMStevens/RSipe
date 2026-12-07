# Deployment

A merge to `main` builds, tests and ships RSipe to the server. A script there switches to the new release, and back again when it is not healthy. Pull requests run the same checks without the deploy. A push to `main` or a pull request that changes only files in `docs/` or Markdown files starts no CI run. Requirements: R7 (the size check), R8 (the deploy), R9 and R10 (the server side).

This page is an overview. The details are in the comments of [`ci.yml`](../../.github/workflows/ci.yml) and the files in [`deploy/`](../../deploy).

## On GitHub Actions

`ci.yml` has two jobs. A change to only `docs/` or Markdown files starts neither: no Markdown file is a build input. For a pull request, GitHub checks all the files the PR changes, not only its last commit.

1. **build**, on every PR and on `main`. First `shellcheck` on every shell script, the tests of the deploy script against fake releases, and a test of the Apache directives in a local Apache. Then a locked restore, `dotnet format --verify-no-changes`, a Release build, the tests, and the tests of the size check. It then publishes `RSipe.App` for `linux-x64` without a .NET runtime of its own, checks that, and checks the download size of `/app` (below). The publish compiles the client's start methods ahead of time with the `wasm-tools` workload, which the job installs; see [partial AOT](../fast-start.md#partial-aot). It builds the EF Core migration bundle and runs it once against a new database file. On `main` it packs the release as a tarball, kept for 1 day. The checks share one job, because GitHub rounds each job up to a whole minute.
2. **deploy**, only on `main` and only when the repository variable `DEPLOY_ENABLED` is `true`: sends the tarball to the server over SSH, then checks `https://rsipe.com/api/v1/health` for this commit's version.

The build job has no access to any secret.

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
    Script->>Migrate: systemctl start, runs efbundle
    Migrate-->>Script: Done (failed: stop, the live release stays)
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
2. It runs the migration bundle through `rsipe-com-migrate.service`, in the same sandbox as the app. When the migration fails, the deploy stops and the live release stays as it is.
3. It moves the release to `~/app/releases/`, points the `current` symlink at it and restarts `rsipe-com.service`.
4. It checks the [health](health.md) on the server. When that fails, it points `current` back at the previous release, restarts again and checks the health again. The deploy fails either way, and its message says whether the previous release is healthy. A first deploy has no previous release: it just fails.
5. It keeps the newest 3 releases.

The database file, `~/app/data/rsipe.db`, sits outside the releases. A rollback moves the code back, not the database schema, so every migration must also work with the release before it.

## Download size

`.github/scripts/check-download-size.sh` adds up every file under `wwwroot/app/` in the publish output, without `.map` files, each at the size of its `.br` copy where one exists. Above 2900 KiB the build fails. The job summary lists the total and the 10 largest files.

## Around the app

- The app runs as the systemd service `rsipe-com` on Ubuntu's ASP.NET Core 10 runtime, at `http://127.0.0.1:5082`. Its sandbox can write only to `~/app/data`.
- Apache passes rsipe.com on to it (`deploy/rsipe-com-ssl.conf`), behind Cloudflare. When the app is down, Apache serves `deploy/rsipe-fallback.html` (R10).
- The DNS, Cloudflare and the redirect from rsepi.com (R9) are set up outside this repo.

## Files

- [`.github/workflows/ci.yml`](../../.github/workflows/ci.yml), [`.github/scripts/check-download-size.sh`](../../.github/scripts/check-download-size.sh), [`.github/dependabot.yml`](../../.github/dependabot.yml)
- [`deploy/rsipe-com-deploy.sh`](../../deploy/rsipe-com-deploy.sh), [`deploy/rsipe-com.service`](../../deploy/rsipe-com.service), [`deploy/rsipe-com-migrate.service`](../../deploy/rsipe-com-migrate.service), [`deploy/sudoers.rsipe-com`](../../deploy/sudoers.rsipe-com)
- [`deploy/rsipe-com-ssl.conf`](../../deploy/rsipe-com-ssl.conf), [`deploy/rsipe-fallback.html`](../../deploy/rsipe-fallback.html)
- [`deploy/tests/`](../../deploy/tests), [`.github/scripts/tests/`](../../.github/scripts/tests)
