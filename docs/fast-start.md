# Fast start

RSipe must open fast from the device's cache: the target is a median under 0.5 s for 5 cached starts on a Pixel 9 Pro (R6). These rules keep it fast as features are added. Every feature follows them, and a PR that breaks one says why.

## Why the first render costs time

In the browser, .NET runs most code in an interpreter. The interpreter turns each method into its own code the first time the method runs, and it does that again on every start: nothing is kept between starts. In one profiled cached start on a phone (an ASUS Zenfone 9, 7 Dec 2026), that step took about 350 of 720 ms of CPU time. So every method that runs before the first render adds to every start.

## Rules

1. **Before the first render, run only what the first screen needs.** `Program.cs` and the `OnInitialized` methods of the layout and the first page all run before the first screen shows.
2. **No `IJSRuntime` calls before the first render:** they send their arguments and results as JSON. Call the browser through [`[JSImport]`](https://learn.microsoft.com/aspnet/core/blazor/javascript-interoperability/import-export-interop) instead.
3. **No JSON before the first render.** Keep a value the first screen needs as plain text in `localStorage`.
4. **No HTTP before the first render.**
5. **Start that work after the first render**, in `OnAfterRenderAsync` when `firstRender` is true, behind `await Task.Yield()`, so the browser paints the first screen before the work runs.
6. **Show cached data at the first render, and fresh data after.** The home page does this with the API version: first the answer cached on the device, marked "(from cache)", then the fresh one.
7. **Load rarely used parts later**, as [lazy-loaded assemblies](https://learn.microsoft.com/aspnet/core/blazor/webassembly-lazy-load-assemblies), so they are not part of the first download or of the start.

## Where `main` breaks the rules

`MainLayout` calls `ApiStatus.Start()` in `OnInitialized`. So before the first render, `ApiStatus`:

- reads the cached health answer through `IJSRuntime`, and parses it as JSON;
- subscribes to the foreground event through `IJSRuntime`;
- starts the health check over HTTP.

## How to measure

- **The start-times page,** `/app/start-times` in the installed app, shows the last 5 start times and their median: the number R6 sets the target for. See [App start](features/app-start.md).
- **Two builds on a phone:** a script in the project notes runs build A and build B on a phone connected over adb, in the order A B B A. Compare builds only within one batch: the phone's speed drifted 5 to 8% between batches.
- **The first download:** CI reports its size and fails above 2900 KiB. See [Deployment](features/deployment.md#download-size).
