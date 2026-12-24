# Download size

`.github/scripts/check-download-size.sh` adds up every file under `wwwroot/app/` in the publish output, without `.map` files, each at the size of its `.br` copy where one exists. Above 3210 KiB the build fails ([record 23](../decisions/20261207-start-speed.md#23-may-the-download-budget-go-up-for-the-at-home-list), temporary until the investigation into what to cut has run). The job summary lists the total and the 10 largest files. It also adds up `wwwroot/scanner/` (the [barcode reader](barcode-scan.md#the-scan-in-the-browser), loaded on demand) the same way, fails above 400 KiB, and fails when `service-worker-assets.js` names the folder, so it can't slip into the first download.

The publish ships the client's CSS and JS without their comments ([record 15](../decisions/20261207-start-speed.md#15-how-do-the-clients-css-and-js-ship-without-their-comments)). `.github/scripts/strip-comments.mjs` strips them, run from a target in `RSipe.Client.csproj` that runs only in a Release publish. The publish then uses the stripped copies from `obj/strip-comments/`, so the `.br` and `.gz` copies, the fingerprints and the hashes in `service-worker-assets.js` all come from the stripped files, and the published `service-worker.js` is the stripped `service-worker.published.js`. The source files stay untouched: a build, the tests and Development keep the readable files and need no Node. Comments that must stay do (`/*!`, `@license`, `@preserve`, `sourceMappingURL` lines), and so does the SDK's own `/* Manifest version: */` stamp on the published `service-worker.js`. The runtime scripts under `_framework/` come from the .NET packs and keep their comments. Measured 2026-12-21, local publishes of `main` and the branch from one folder: 3040.6 against 3013.6 KiB, 27.0 KiB less.

The client ships without .NET's culture and time zone data ([Languages](languages.md#days-without-time-zone-data)); without the time zone data the download is 71.5 KiB smaller (local `linux-x64` publishes on 2026-12-22: 3094.8 against 3023.3 KiB). The server's assemblies are [precompiled](../architecture.md#build-settings): the publish folder goes from 48.9 to 70.3 MB and its `tar.gz` from 21.3 to 30.3 MiB (same publishes).

A publish on a Windows PC counts about 5 KiB less than the same commit in CI on Linux (measured 5.1 to 5.7 KiB on 2026-12-21, almost all of it in `dotnet.native.wasm`). The budget fails on the CI number, so a local pass close to the budget can still fail there.

## Files

- [`.github/scripts/check-download-size.sh`](../../.github/scripts/check-download-size.sh), [`.github/scripts/strip-comments.mjs`](../../.github/scripts/strip-comments.mjs), [`.github/scripts/publish-app.sh`](../../.github/scripts/publish-app.sh)
- The publish target that strips: [`src/RSipe.Client/RSipe.Client.csproj`](../../src/RSipe.Client/RSipe.Client.csproj)
- The [build job](deployment.md#on-github-actions) that runs them: [`.github/workflows/ci.yml`](../../.github/workflows/ci.yml)
