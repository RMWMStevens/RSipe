# Fast start

RSipe must open fast from the device's cache: the target is a median under 0.5 s for 5 cached starts on a Pixel 9 Pro (R6). These rules keep it fast as features are added. Every feature follows them, and a PR that breaks one says why.

## Why the first render costs time

In the browser, .NET runs code in an interpreter, except the methods that [partial AOT](#partial-aot) compiles ahead of time. The interpreter turns each method into its own code the first time the method runs, and it does that again on every start: nothing is kept between starts. In one profiled cached start without AOT on a phone (an ASUS Zenfone 9, 7 Dec 2026), that step took about 350 of 720 ms of CPU time. So every method that runs before the first render adds to every start.

## Rules

1. **Before the first render, run only what the first screen needs.** `Program.cs` and the `OnInitialized` methods of the layout and the first page all run before the first screen shows.
2. **No `IJSRuntime` calls before the first render:** they send their arguments and results as JSON, and the first call with a new argument type builds its JSON metadata first. Call the browser through [`[JSImport]`](https://learn.microsoft.com/aspnet/core/blazor/javascript-interoperability/import-export-interop) instead, as `BrowserStorage`, `StartTimeStore` and `AppCulture` do.
3. **No JSON before the first render.** Keep a value the first screen needs as plain text in `localStorage`, as `ApiStatus` does with the API version (`rsipe.apiVersion`) and `AccountStore` with the signed-in member (`rsipe.account`).
4. **No HTTP before the first render.**
5. **Start that work after the first render**, in `OnAfterRenderAsync` when `firstRender` is true, behind `await Task.Yield()`, so the browser can show the first screen before the work runs. `MainLayout` (through `ApiStatus.StartChecksAsync`, for `GET /api/v1/me`, and for the path that [motion](features/motion.md) compares), `UpdateBanner`, `InstallBanner`, `FocusAfterStart`, `StepTimerBar` (the stored timers) and `ShoppingButton` (the stored shopping list) do this. `InvitationNotice` does the same on every render, and only while the list of waiting invitations is still to be asked for: the account's answer arrives after the first render and asks for the list then.
6. **Show cached data at the first render, and fresh data after.** The start screen does this with the recipe list: first the list kept on the device as plain text (`rsipe.recipes`), then the fresh one; see [Recipes](features/recipes.md#the-start-screen-and-fast-start). "About this version" does it with the API version, marked "(from cache)" until the fresh one comes.
7. **Load rarely used parts later**, as [lazy-loaded assemblies](https://learn.microsoft.com/aspnet/core/blazor/webassembly-lazy-load-assemblies), so they are not part of the first download or of the start. A script loads the same way with `JSHost.ImportAsync` when it is first needed: the [step timers](features/step-timers.md#fast-start) load `js/step-timers.js` only when a timer exists, a recipe page shows a step, or cooking mode opens (the tap on "Start" needs it ready, see [Cooking mode](features/cooking-mode-details.md#fast-start)), and the [photo field](features/photos.md#in-the-browser) loads `js/photo.js` only when page 1 of the editor opens, the [offline copies](features/offline-recipes.md#fast-start) load `js/copies.js` (the copies and their photos) only after the start screen's fresh list, a failed recipe call, a recipe read while the API is unreachable or the end of a session, and the type picker (the filters panel and editor page 1) loads `js/type-row.js` after its first render, see [Recipe editor](features/recipe-editor.md#the-editor). The [barcode scan](features/barcode-scan.md#the-scan-in-the-browser) loads `js/barcode.js` only when the scanner opens, and its ZXing reader only when the browser has no `BarcodeDetector`, from `/scanner/`, which is neither in the first download nor in the service worker's file list. The Scan button is on the Import page, so the start loads no scan code. `js/push.js` loads with the Settings page, and 10 s after a start on a device with the [freezer reminder](features/freezer-reminders.md#turning-it-on) or the [group invitation notices](features/group-invitation-notices.md#settings-and-the-subscription) on. The start screen's invitation line and the account button's badge add no request while no invitation waits: the count comes with `GET /api/v1/me`, and the list is asked after the first render only while the count is above 0 ([the count and the line](features/group-invitation-notices.md#the-count-and-the-line)).
8. **No `@bind` on an enum.** Its converter keeps `System.ComponentModel.TypeConverter` and five more assemblies in the first download, which the app loads at every start: two enum selects in the editor cost 63 KiB (local publish, 8 Dec 2026). Use `value` with `@onchange` and `Enum.TryParse`, as `IngredientForm` and `EditBasics` do.

Two exceptions on `main`:

- On every start, `StartTimeStore.RecordOnce` reads and writes the start times as JSON in the first `OnAfterRender`, without `Task.Yield()`. It runs after `performance.now()`, so the start time doesn't include it. Plain text instead of JSON measured no faster (7 Dec 2026).
- The start-times page reads its list of start times as JSON in `OnInitialized`. So a start on `/app/start-times` parses JSON before its first render.

## Partial AOT

R7 asks for it. The publish compiles the methods that run at start to WebAssembly ahead of time (`RunAOTCompilation` and `WasmAotProfilePath` in `RSipe.Client.csproj`). The list of those methods is `src/RSipe.Client/AotProfile/startup.aotprofile`. All other code stays in the interpreter. Measured on an ASUS Zenfone 9 (7 Dec 2026, see the comment in `RSipe.Client.csproj`), a cached start is about 85 ms faster than without AOT. It is also 65 ms faster than AOT for all code, whose 14 MB of WebAssembly take longer to load.

Record the list again after bigger code changes and after a .NET update. Before you commit the new list, publish and run `.github/scripts/check-download-size.sh`: a new list can grow the first download over its 3,050 KiB budget (see the bullet on the recipe page crash below):

```sh
cd tools/record-aot-profile
npm ci
node record-aot-profile.mjs
```

It needs git, the .NET SDK with the `wasm-tools` workload, and Google Chrome. It publishes a copy of the repo with .NET's AOT profiler (`-p:RecordAotProfile=true`), opens the app in Chrome with a Dutch browser language, and saves the list after a cached start and a tap on a recipe card (the recipe page). Before it saves, it publishes the copy with the new list as a normal build and opens a recipe page in it, by a tap on a card and by its address: a list that crashes that page is not saved (the check alone: `node record-aot-profile.mjs --check <list file>`). The API answers in the recording are synthetic, in the script.

- A stale list makes the start slower, not wrong: a method that is not on it runs in the interpreter.
- After a new list, publish locally from a clean `obj` folder (delete `src/RSipe.Client/obj` and `src/RSipe.App/obj`). A publish on top of an earlier AOT publish crashed at the first change of the recipe list ("NIY encountered" in `RenderTreeDiffBuilder`), and a clean publish of the same commit did not (local runs, 8 Dec 2026). CI always publishes from a clean checkout.
- **A list recorded on the start screen only can crash the recipe page.** A build with a list that was recorded on the start screen only stops on `/app/recipes/{id}` with a Mono assertion (`interp.c:2737`, `mono_error_assert_ok` in `init_jit_call_info`). Measured 14 Dec 2026 with local publishes and every page of the app opened by address: that list crashes 6 of 12 pages (the recipe page, cooking mode, both editors, Settings and Account); a list recorded with a tap on a recipe card renders all 12.
    - Cause, as far as it is known: with Mono's AOT log on (`MONO_LOG_LEVEL=debug` and `MONO_LOG_MASK=aot`, as environment variables of the browser runtime) the line before the assertion is `AOT NOT FOUND: (wrapper other) object:gsharedvt_out_sig (int&,object&,byte&,intptr)`. Interpreted code calls a generic method that is in the AOT image, and the wrapper the interpreter needs for that call is not in it. It is [dotnet/runtime issue 138806](https://github.com/dotnet/runtime/issues/138806), open. A call from compiled code to compiled code needs no wrapper (the issue says so too), which may be why recording the page fixes it (not proven). ⚠️ UNCERTAIN: which RSipe method makes the call. The log shows the recipe page's servings code (`ServingRules`, decimal maths) just before it (requires human review).
    - Fix: the recording taps a recipe card before it saves, and the check above refuses a list that crashes the page. A new page with new generic calls from code that no list reaches may hit the same stop: open it on a local publish, and add it to the recording if it crashes.
    - The list in the repo is still the one recorded on 8 Dec 2026, before the theme button moved to the [Settings page](features/settings.md); every recording made before the fix crashed. It passes the check above (14 Dec 2026). A recording with the fix (the same day) renders every page too, but was not committed. Zenfone, 5 starts a run in the order A B B A: the old list 557 and 568 ms, the new list 530 and 552 ms (a gain inside the spread). The first download grew from 2,850 to 3,049 KiB, over the budget of that day (2,900 KiB). The next recording needs a size budget decision with it ([record 11](decisions/20261207-start-speed.md#11-should-the-fresh-aot-start-list-go-in-if-it-is-over-the-download-budget)).
- The list must hold `TimerQueue.TimerHandler` and `ThreadPool.BackgroundJobHandler`. Without them, the app crashes at its first timer or thread pool job. The recording checks that both are on it.
- Only the recording build has the code in `AotProfile/AotProfileRecorder.cs` (behind `#if RECORD_AOT_PROFILE`) and ships `wwwroot/RSipe.Client.lib.module.js`. The module turns the profiler on, and `AotProfileRecorder` marks where the profiler hands over the list.
- The recording uses .NET's AOT profiler, which Microsoft does not document for apps (an undocumented trick). If a .NET update breaks it, publish with AOT for all code or without AOT until the recording works again.

## How to measure

- **The start-times page,** `/app/start-times` in the installed app, shows the last 5 start times and their median: the number R6 sets the target for. See [App start](features/app-start.md). The tools read a start's time from `<html data-start-time>`, which the first render sets on whichever page the app starts.
- **The AOT recording** answers the health check, `GET /api/v1/me` and the recipe list itself, with a member and 30 synthetic recipes, so the recorded start takes a signed-in member's path: the cached member and list at the first render, then the fresh ones.
- **Two builds on a phone:** a script in the project notes runs build A and build B on a phone connected over adb, in the order A B B A. Compare builds only within one batch: the phone's speed drifted 5 to 8% between batches.
- **Two builds in CI:** the [start-time check](features/deployment.md#start-time-check) compares a PR's cached start with its base's on a GitHub runner, when the PR gets the label `start-time`.
- **The first download:** CI reports its size and fails above 3050 KiB. See [Deployment](features/deployment.md#download-size).

## Files

- `src/RSipe.Client/RSipe.Client.csproj`, `src/RSipe.Client/AotProfile/`
- `src/RSipe.Client/wwwroot/RSipe.Client.lib.module.js`, `src/RSipe.Client/wwwroot/js/update.js`
- `tools/record-aot-profile/record-aot-profile.mjs`, `tools/measure-start/compare-start.mjs`, `tools/chrome-profile.mjs`
- `src/RSipe.Client/Services/ApiStatus.cs`, `src/RSipe.Client/Services/BrowserStorage.cs`, `src/RSipe.Client/Services/StartTimeStore.cs`, `src/RSipe.Client/Services/RecipeListStore.cs`, `src/RSipe.Client/Services/AccountStore.cs`
- `src/RSipe.Client/Pages/RecipeList.razor`, `RecipeSearchPage.cs`, `src/RSipe.Client/Components/RecipeCardList.razor`, `RecipeListHead.razor`, `src/RSipe.Lib/Recipes/RecipeListText.cs`, `src/RSipe.Lib/Text/StoredText.cs` (the separators and the number reader the stored texts of the list, the timers, the cooking place and the shopping list share)
- `src/RSipe.Client/Layout/MainLayout.razor`, `src/RSipe.Client/Layout/FocusAfterStart.razor`, `src/RSipe.Client/Layout/UpdateBanner.razor`, `src/RSipe.Client/Layout/StepTimerBar.razor`
- `src/RSipe.Client/Services/StepTimerService.cs`, `src/RSipe.Client/Services/StepTimerScript.cs`, `src/RSipe.Client/wwwroot/js/step-timers.js`
- `src/RSipe.Client/Services/CookingStore.cs`, `src/RSipe.Client/Pages/CookingPage.razor`, `src/RSipe.Client/Pages/CookingPage.Loading.cs`
- `src/RSipe.Client/Services/ShoppingStore.cs`, `src/RSipe.Client/Pages/ShoppingPage.razor`, `src/RSipe.Client/Layout/ShoppingButton.razor`
- `src/RSipe.Client/Services/PhotoScript.cs`, `src/RSipe.Client/wwwroot/js/photo.js`
- `src/RSipe.Client/Services/TypeRowScript.cs`, `src/RSipe.Client/wwwroot/js/type-row.js`
- `src/RSipe.Client/Scanning/BarcodeScript.cs`, `src/RSipe.Client/wwwroot/js/barcode.js`, `src/RSipe.Client/wwwroot/css/scan.css`
