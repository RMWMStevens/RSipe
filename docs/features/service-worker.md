# Service worker cache

The app starts from the files the browser keeps, so it opens fast and also without a connection, and a new version replaces them as a whole. This page says what the service worker caches and what the server does for `/app/`. Where it sits in the start: [App start](app-start.md).

## The service worker cache

The published worker, `service-worker.published.js`, works as follows:

- **Install:** it reads the asset list `service-worker-assets.js`, which the build writes, and caches each file in it of the types the worker lists (code, `.wasm`, data, styles, images and the manifest), with its hash. It leaves out `.map` files and the worker itself. The cache is named `offline-cache-{version}`, with the version from the asset list.
  - **A new version copies what did not change.** For each file it looks in the caches of older versions and copies a file whose SHA-256 equals the hash in the new list. The rest is downloaded, and so is a damaged copy or one that can't be read. HTML is always asked from the server: its headers carry the page's Content Security Policy, which a copy would keep old. A failed download fails the whole install, and the old version stays.
  - Measured on 22 Dec 2026 on the development PC (Edge, two local publishes, one run each way): an update from the build of `main` to the build with this asked for 7 files: the worker, its asset list and 5 of the 71 cached files. With `main`'s worker, the other way round, it asked for 73: the same 2 and all 71, of which 64 answered 304. Both transferred about 1.8 MB.
- **Activate:** it deletes the caches of older versions. The cache of the kept photos (`rsipe-photos`) has no version and is not touched: the app fills and empties it ([Offline recipes](offline-recipes.md#photos)).
- **A photo of a recipe:** it looks in `rsipe-photos` (ignoring the `Vary` header, because an `<img>` sends other `Accept` headers than the `fetch` that kept the file) and goes to the network when the file is not there. The photo's name changes with the photo, so a kept answer is never old.
- **A new version** waits until the page applies it by itself (a start nobody touched yet, or the app in the background, when a reload loses nothing) or the user taps the update banner. See [App updates](app-updates.md).
- **A push** shows the [freezer reminder](freezer-reminders.md), and a tap on it opens the week page. A push of a [group invitation](group-invitation-notices.md#the-notification) has the buttons Accept and Decline, which the worker answers itself, and a tap on it opens the Groups page. A push of a [photo import](photo-import.md) opens Home, and one about a [join request](join-requests.md#telling-the-admin) opens the People page.

The landing page at `/` registers the same worker, with the same options, so the app is often in the cache before its first start. See [Landing page](landing-page.md#pre-download).

In development, `service-worker.js` does nothing, so every load comes from the network and a change shows at once. The publish replaces it with `service-worker.published.js`.

## On the server

- `/app` redirects to `/app/` with a 301.
- A path under `/app/` that is not a file gets the client's `index.html`, so a deep link such as `/app/start-times` reloads. A missing file, such as a wrong name under `/app/_framework/`, gets 404.
- Files without a hash in their name (`index.html`, `service-worker.js`, `service-worker-assets.js`, `manifest.webmanifest`) get `Cache-Control: no-cache`, so the browser checks for a new version each time.
- A browser that sends `Accept-Encoding` gets the framework files compressed.
- `StaticWebAssetBasePath` in `RSipe.Client.csproj` puts the client's files under `/app/`, and `<base href="/app/">` in its `index.html` tells Blazor its base path.

## Files

- `src/RSipe.Client/wwwroot/service-worker.js`, `src/RSipe.Client/wwwroot/service-worker.published.js`
- `src/RSipe.App/Hosting/ClientHostingExtensions.cs`
- `tests/RSipe.App.Tests/ClientHostingTests.cs`, `tests/js/service-worker.test.mjs`
