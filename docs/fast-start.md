# Fast start

RSipe must open fast from the device's cache: the target is a median under 0.5 s for 5 cached starts on a Pixel 9 Pro (R6). These rules keep it fast as features are added. Every feature follows them, and a PR that breaks one says why.

## Why the first render costs time

In the browser, .NET runs code in an interpreter, except the methods that [partial AOT](#partial-aot) compiles ahead of time. The interpreter turns each method into its own code the first time the method runs, and it does that again on every start: nothing is kept between starts. In one profiled cached start without AOT on a phone (an ASUS Zenfone 9, 7 Dec 2026), that step took about 350 of 720 ms of CPU time. So every method that runs before the first render adds to every start.

## Rules

1. **Before the first render, run only what the first screen needs.** `Program.cs` and the `OnInitialized` methods of the layout and the first page all run before the first screen shows.
2. **No `IJSRuntime` calls before the first render:** they send their arguments and results as JSON, and the first call with a new argument type builds its JSON metadata first. Call the browser through [`[JSImport]`](https://learn.microsoft.com/aspnet/core/blazor/javascript-interoperability/import-export-interop) instead, as `BrowserStorage`, `StartTimeStore` and `AppCulture` do.
3. **No JSON before the first render.** Keep a value the first screen needs as plain text in `localStorage`, as `ApiStatus` does with the API version (`rsipe.apiVersion`) and `AccountStore` with the signed-in member (`rsipe.account`).
4. **No HTTP before the first render.**
5. **Start that work after the first render**, in `OnAfterRenderAsync` when `firstRender` is true, behind `await Task.Yield()`, so the browser can show the first screen before the work runs. `MainLayout` (through `ApiStatus.StartChecksAsync`, for `GET /api/v1/me`, and for the path that [motion](features/motion.md) compares), `UpdateBanner`, `FocusAfterStart`, `StepTimerBar` (the stored timers) and `ShoppingButton` (the stored shopping list) do this.
6. **Show cached data at the first render, and fresh data after.** The start screen does this with the recipe list: first the list kept on the device as plain text (`rsipe.recipes`), then the fresh one; see [Recipes](features/recipes.md#the-start-screen-and-fast-start). "About this version" does it with the API version, marked "(from cache)" until the fresh one comes.
7. **Load rarely used parts later**, as [lazy-loaded assemblies](https://learn.microsoft.com/aspnet/core/blazor/webassembly-lazy-load-assemblies), so they are not part of the first download or of the start. A script loads the same way with `JSHost.ImportAsync` when it is first needed: the [step timers](features/step-timers.md#fast-start) load `js/step-timers.js` only when a timer exists, a recipe page shows a step, or cooking mode opens (the tap on "Start" needs it ready, see [Cooking mode](features/cooking-mode-details.md#fast-start)), and the [photo field](features/photos.md#in-the-browser) loads `js/photo.js` only when page 1 of the editor opens, the [offline copies](features/offline-recipes.md#fast-start) load `js/copies.js` (the copies and their photos) only after the start screen's fresh list, a failed recipe call or the end of a session, and the type picker (the filters panel and editor page 1) loads `js/type-row.js` after its first render, see [Recipe editor](features/recipe-editor.md#the-editor).
8. **No `@bind` on an enum.** Its converter keeps `System.ComponentModel.TypeConverter` and five more assemblies in the first download, which the app loads at every start: two enum selects in the editor cost 63 KiB (local publish, 8 Dec 2026). Use `value` with `@onchange` and `Enum.TryParse`, as `IngredientForm` and `EditBasics` do.

Two exceptions on `main`:

- On every start, `StartTimeStore.RecordOnce` reads and writes the start times as JSON in the first `OnAfterRender`, without `Task.Yield()`. It runs after `performance.now()`, so the start time doesn't include it. Plain text instead of JSON measured no faster (7 Dec 2026).
- The start-times page reads its list of start times as JSON in `OnInitialized`. So a start on `/app/start-times` parses JSON before its first render.

## Partial AOT

R7 asks for it. The publish compiles the methods that run at start to WebAssembly ahead of time (`RunAOTCompilation` and `WasmAotProfilePath` in `RSipe.Client.csproj`). The list of those methods is `src/RSipe.Client/AotProfile/startup.aotprofile`. All other code stays in the interpreter. Measured on an ASUS Zenfone 9 (7 Dec 2026, see the comment in `RSipe.Client.csproj`), a cached start is about 85 ms faster than without AOT. It is also 65 ms faster than AOT for all code, whose 14 MB of WebAssembly take longer to load.

Record the list again after bigger code changes and after a .NET update, and commit the new list:

```sh
cd tools/record-aot-profile
npm ci
node record-aot-profile.mjs
```

It needs git, the .NET SDK with the `wasm-tools` workload, and Google Chrome. It publishes a copy of the repo with .NET's AOT profiler (`-p:RecordAotProfile=true`), opens the app in Chrome with a Dutch browser language, and saves the list after a cached start.

- A stale list makes the start slower, not wrong: a method that is not on it runs in the interpreter.
- After a new list, publish locally from a clean `obj` folder (delete `src/RSipe.Client/obj` and `src/RSipe.App/obj`). A publish on top of an earlier AOT publish crashed at the first change of the recipe list ("NIY encountered" in `RenderTreeDiffBuilder`), and a clean publish of the same commit did not (local runs, 8 Dec 2026). CI always publishes from a clean checkout.
- After a new list, open a recipe page on a local publish. A list recorded with the theme button on the start screen gave a build that stopped on `/app/recipes/{id}` with a Mono assertion (`interp.c:2737`), also from a clean source tree, in two recordings; the same code with the list from before the theme button, and that list recorded again without the theme button, render the page (local runs, 8 Dec 2026). So the list in the repo is one recorded before the theme button existed, with the login's start methods in it. The theme button has since moved to the [Settings page](features/settings.md), which the list never held. Why that mix of compiled and interpreted code fails is not known. On 14 Dec 2026, with the theme button on the Settings page, two more local recordings gave the same stop on the recipe page, so the list in the repo is still the old one.
- The list must hold `TimerQueue.TimerHandler` and `ThreadPool.BackgroundJobHandler`. Without them, the app crashes at its first timer or thread pool job. The recording checks that both are on it.
- Only the recording build has the code in `AotProfile/AotProfileRecorder.cs` (behind `#if RECORD_AOT_PROFILE`) and ships `wwwroot/RSipe.Client.lib.module.js`. The module turns the profiler on, and `AotProfileRecorder` marks where the profiler hands over the list.
- The recording uses .NET's AOT profiler, which Microsoft does not document for apps (an undocumented trick). If a .NET update breaks it, publish with AOT for all code or without AOT until the recording works again.

## How to measure

- **The start-times page,** `/app/start-times` in the installed app, shows the last 5 start times and their median: the number R6 sets the target for. See [App start](features/app-start.md). The tools read a start's time from `<html data-start-time>`, which the first render sets on whichever page the app starts.
- **The AOT recording** answers the health check, `GET /api/v1/me` and the recipe list itself, with a member and 30 synthetic recipes, so the recorded start takes a signed-in member's path: the cached member and list at the first render, then the fresh ones.
- **Two builds on a phone:** a script in the project notes runs build A and build B on a phone connected over adb, in the order A B B A. Compare builds only within one batch: the phone's speed drifted 5 to 8% between batches.
- **Two builds in CI:** the [start-time check](features/deployment.md#start-time-check) compares a PR's cached start with its base's on a GitHub runner, when the PR gets the label `start-time`.
- **The first download:** CI reports its size and fails above 2900 KiB. See [Deployment](features/deployment.md#download-size).

## Files

- `src/RSipe.Client/RSipe.Client.csproj`, `src/RSipe.Client/AotProfile/`
- `src/RSipe.Client/wwwroot/RSipe.Client.lib.module.js`, `src/RSipe.Client/wwwroot/js/update.js`
- `tools/record-aot-profile/record-aot-profile.mjs`, `tools/measure-start/compare-start.mjs`
- `src/RSipe.Client/Services/ApiStatus.cs`, `src/RSipe.Client/Services/BrowserStorage.cs`, `src/RSipe.Client/Services/StartTimeStore.cs`, `src/RSipe.Client/Services/RecipeListStore.cs`, `src/RSipe.Client/Services/AccountStore.cs`
- `src/RSipe.Client/Pages/RecipeList.razor`, `RecipeSearchPage.cs`, `src/RSipe.Client/Components/RecipeCardList.razor`, `RecipeListHead.razor`, `src/RSipe.Lib/Recipes/RecipeListText.cs`, `src/RSipe.Lib/Text/StoredText.cs` (the separators and the number reader the stored texts of the list, the timers, the cooking place and the shopping list share)
- `src/RSipe.Client/Layout/MainLayout.razor`, `src/RSipe.Client/Layout/FocusAfterStart.razor`, `src/RSipe.Client/Layout/UpdateBanner.razor`, `src/RSipe.Client/Layout/StepTimerBar.razor`
- `src/RSipe.Client/Services/StepTimerService.cs`, `src/RSipe.Client/Services/StepTimerScript.cs`, `src/RSipe.Client/wwwroot/js/step-timers.js`
- `src/RSipe.Client/Services/CookingStore.cs`, `src/RSipe.Client/Pages/CookingPage.razor`
- `src/RSipe.Client/Services/ShoppingStore.cs`, `src/RSipe.Client/Pages/ShoppingPage.razor`, `src/RSipe.Client/Layout/ShoppingButton.razor`
- `src/RSipe.Client/Services/PhotoScript.cs`, `src/RSipe.Client/wwwroot/js/photo.js`
- `src/RSipe.Client/Services/TypeRowScript.cs`, `src/RSipe.Client/wwwroot/js/type-row.js`
