# Update banner

After a new deploy, an open app shows "New version, tap to update" ("Nieuwe versie, tik om bij te werken"). A tap switches to the new version, reloads the page and shows the new version number. Requirement: R4. The banner fades in (200 ms; a slide would push the page down bit by bit): see [Motion](motion.md).

## How it works

Each build writes `service-worker-assets.js`: the list of app files with their hashes, and a version. The service worker imports that file, so after a deploy the browser finds a new worker.

```mermaid
sequenceDiagram
    actor User
    participant JS as js/app.js
    participant Browser
    participant New as New service worker
    participant Server as rsipe.com
    participant Banner as UpdateBanner (.NET)

    Note over Server: A deploy puts a new version live
    JS->>Browser: registration.update(), when the app is back in the foreground
    Browser->>Server: GET service-worker.js and service-worker-assets.js
    Server-->>Browser: A new asset list
    Browser->>New: Install the new worker
    New->>Server: Download the new app files
    New->>New: Cache them in offline-cache-{new version}
    Note over New: Installed, waits
    Browser-->>JS: statechange: installed, while the old worker controls the page
    JS->>Banner: OnUpdateReady()
    Banner-->>User: "New version, tap to update"
    User->>Banner: Tap
    Banner->>JS: rsipe.update.apply()
    JS->>New: postMessage SKIP_WAITING
    New->>New: skipWaiting(), activate, delete older caches
    Browser-->>JS: controllerchange
    JS->>Browser: location.reload()
    Note over User,Server: The page loads from the new cache and shows the new version
```

1. **The browser looks for a new worker** when the app loads. `js/app.js` also calls `registration.update()` each time the app comes back to the foreground, because an app left open on a phone would otherwise only check on a navigation. The worker is registered with `updateViaCache: 'none'`, and the server sends the worker files with `Cache-Control: no-cache`, so each check reaches the server.
2. **The new worker installs** next to the old one. It downloads the new files into its own cache, `offline-cache-{version}`. Then it waits: it does not take over by itself.
3. **`js/app.js` sees the waiting worker:** one that already waits when the page loads, or one that reaches `installed` while the old worker controls the page.
4. **The banner shows.** After its first render, behind `Task.Yield()`, `UpdateBanner` subscribes with `rsipe.update.subscribe`. `app.js` calls its `OnUpdateReady` method at once when a worker already waits, or as soon as one does. The button sits in a `role="status"` region that is always on the page, so a screen reader announces it when it arrives.
5. **A tap** calls `rsipe.update.apply`, which sends `{ type: 'SKIP_WAITING' }` to the waiting worker. The worker calls `skipWaiting()`, becomes active and deletes the caches of older versions.
6. **The page reloads** on `controllerchange`, but only after a tap in this window. The new worker serves the new files, and "About this version" shows the new app version.

When the app is open in two windows, a tap in one activates the new worker for both. The other window keeps its banner, and a tap there reloads at once.

## Files

- `src/RSipe.Client/Layout/UpdateBanner.razor`
- `src/RSipe.Client/wwwroot/js/app.js` (`rsipe.update`)
- `src/RSipe.Client/wwwroot/service-worker.published.js`
- `src/RSipe.Client/Resources/Strings.resx`, `src/RSipe.Client/Resources/Strings.nl.resx` (`UpdateBanner`)
- `src/RSipe.App/Hosting/ClientHostingExtensions.cs`, `tests/RSipe.App.Tests/ClientHostingTests.cs` (`Cache-Control` of the worker files)
