# App updates

After a deploy, a new version of the app applies by itself, when that disturbs nobody: at a start where nothing was touched yet, or when the app goes to the background. When it cannot, the app shows "New version, tap to update" ("Nieuwe versie, tik om bij te werken"), and a tap applies it. Requirement: R4 (the banner); the automatic apply is a feature of its own ([record 1](../decisions/20261214-app-updates.md#1-does-a-new-version-apply-by-itself)). The banner fades in (200 ms; a slide would push the page down bit by bit): see [Motion](motion.md). An update also says so, so the reload does not look like a crash: see [What the user sees](#what-the-user-sees).

## How it works

Each build writes `service-worker-assets.js`: the list of app files with their hashes, and a version. The service worker imports that file, so after a deploy the browser finds a new worker.

```mermaid
sequenceDiagram
    participant JS as js/update.js
    participant Browser
    participant New as New service worker
    participant Server as rsipe.com
    participant Banner as UpdateBanner (.NET)

    Note over Server: A deploy puts a new version live
    JS->>Browser: registration.update(), when the app is back in the foreground
    Browser->>Server: GET service-worker.js and service-worker-assets.js
    Server-->>Browser: A new asset list
    Browser->>New: Install the new worker
    New->>Server: Download the changed app files
    New->>New: Cache them in offline-cache-{new version}
    Note over New: Installed, waits
    Browser-->>JS: statechange: installed, while the old worker controls the page
    alt early window or background, and safe to reload
        opt page visible
            JS->>Banner: OnUpdateNotice("updating"), then wait 1 s and check again
        end
        JS->>New: postMessage APPLY_IF_ALONE
        New->>New: only one window of the app? skipWaiting(), activate, delete older caches
        Browser-->>JS: controllerchange
        JS->>Browser: location.reload(), if still safe
    else otherwise
        JS->>Banner: OnUpdateReady()
        Note over Banner: "New version, tap to update"
        Banner->>JS: rsipe.update.apply(), after a tap
        JS->>Banner: OnUpdateNotice("updating")
        JS->>New: postMessage SKIP_WAITING
        Browser-->>JS: controllerchange
        JS->>Browser: location.reload()
    end
    Note over JS,Server: The page loads from the new cache and shows the new version
    JS->>Banner: OnUpdateNotice("updated"), 3 s
```

1. **The browser looks for a new worker** when the app loads. `js/update.js` also calls `registration.update()` each time the app comes back to the foreground, because an app left open on a phone would otherwise only check on a navigation. The worker is registered with `updateViaCache: 'none'`, and the server sends the worker files with `Cache-Control: no-cache`, so each check reaches the server.
2. **The new worker installs** next to the old one. It fills its own cache, `offline-cache-{version}`: it [copies the unchanged files](service-worker.md#the-service-worker-cache) and downloads the rest. Then it waits: it does not take over by itself. A plain reload does not change that, because the old page still counts as a client.
3. **`js/update.js` sees the waiting worker:** one that already waits when the page loads, or one that reaches `installed` while the old worker controls the page.
4. **It applies by itself, or shows the banner.** Both wait until .NET has rendered and `UpdateBanner` subscribed (`rsipe.update.subscribe`), so the banner does not flash before an automatic reload. See the two parts below.
5. **A tap** calls `rsipe.update.apply`, which sends `{ type: 'SKIP_WAITING' }`. The worker calls `skipWaiting()`, becomes active and deletes the caches of older versions. The page reloads on `controllerchange`, whatever it is doing: the user chose it. The new worker serves the new files, and "About this version" shows the new app version.

## What the user sees

An update never reloads the app without a word ([records 5 and 6](../decisions/20261214-app-updates.md#5-what-shows-when-the-app-updates-itself-while-it-is-open)). Three signs, in the update banner's place and colours (`--on-accent` on `--fill`; in the look Ink and yellow they are blue with white text, [Looks and palettes](palettes.md)):

1. **Before the reload: "Updating to the new version…"** ("Bijwerken naar de nieuwe versie…"). A visible page (the early window) shows this bar for 1 s (`updatingNoticeMs`) before the worker is told to take over. After that second, the page is checked again: when the user touched the app or something started that `isSafeToReload` refuses, the bar goes and the tap banner shows. A tap on the banner shows the same bar at once and reloads as before; when no takeover comes in 5 s, the bar goes and the button shows again. A page in the background gets no bar and no wait. The bar stays until the reload: in a local run in headless Chrome on Windows (19 Dec 2026, one run) the takeover took 1.0 s more, so the bar showed about 2 s (on the Zenfone it was under 20 ms, see below).
2. **During the reload: "Updating…"** ("Wordt bijgewerkt…") under the start animation, instead of "Preparing…". Every reload for an update (automatic, in the background, or a tap) sets `sessionStorage` key `rsipe.update-reload` just before it. `js/update.js` reads and removes the key in the head, before the first paint, and sets `data-updating` on `<html>`; `css/app.css` then shows the second caption pair of `index.html`. A later plain reload of the tab reads "Preparing…", and so does a start that finds a key older than a minute (the reload landed on the down page). The caption keeps its reduce-motion pulse.
3. **After the reload: "Updated to the new version"** ("Bijgewerkt naar de nieuwe versie"), for 3 s (`updatedNoticeMs`), once `UpdateBanner` subscribed, which is after the first screen. After a reload in the background it starts when the page is visible again, so a user who was away sees it. It shows once per update. A new version that waits replaces it with the tap banner.

The bars are plain text in the banner's `role="status"` region, so a screen reader announces them. `OnUpdateNotice` and `OnUpdateReady` in `Layout/UpdateBanner.razor` set the bar; `OnUpdateReady` clears it. The region also takes the focus at a tap on the banner, so the focus does not fall back to the top of the page.

## When it applies by itself

Both of these must hold ([records 2](../decisions/20261214-app-updates.md#2-when-may-a-new-version-not-apply-by-itself) to [4 of App updates](../decisions/20261214-app-updates.md#4-what-happens-to-a-version-that-arrives-after-that-window)):

- **The early window is open, or the page is in the background.** The early window runs from the page load until the first `pointerdown`, `keydown` or `wheel`, or until 10 s after the load, whichever comes first. So a version that arrives while the app has just started and nothing was touched applies right away, before anything can be lost. A version that arrives later waits until the page has been hidden for 1 s (the user switches away or locks the phone), then reloads unseen; a version that reaches `installed` while the page is hidden already applies at once. The reload keeps the same URL. Scroll position and search text are lost. Coming back to the app does not start a new window: a version that still waits stays behind the banner until the next time the page goes to the background, or the next start.
- **It is safe to reload** (`isSafeToReload` in `js/update.js`). Not safe: a page with input that lives only in memory (`.cook`, `.sign-in-form` or `.no-pull-refresh` on the page: cooking mode, the sign-in form, the editor, a contributed variation, the import, the food rules, People, the groups pages, Swaps, the admin Ingredients page, the scan page and a scanned box's page, an open meal form, "+" sheet or [ready item or note](day-entries.md) form of the week plan, and an open note form of a recipe; the same marks as pull-to-refresh, see [Pull-to-refresh](#pull-to-refresh)); a step timer on the device (`rsipe.timers` holds one: running, paused or done); a call that changes data that has not answered yet (`js/update.js` wraps `window.fetch` to count them: saves, photo uploads, the import). The editor's draft and a pending photo live on the editor's pages, which carry the mark.

Three more rules:

- **Hidden for 1 s.** A page that unloads (a reload, a link to another page) also goes hidden first. So the page applies only when it is still hidden 1 s later (`hiddenApplyDelayMs`): the timer is gone when the page unloads. Not documented, seen in local runs in Chrome (2026-12-14): a worker told to take over at that moment never took over after that, not even at a tap on the banner.
- **Only one window.** `APPLY_IF_ALONE` makes the worker take over only when it finds one window of the app (`clients.matchAll`, windows under `/app/` only: the install page and share pages do not count). With more, taking over would delete the cache that the other window's lazy scripts (`barcode.js`, `copies.js`, `photo.js`, `push.js`, `step-timers.js`, `type-row.js`) still load from. The worker answers `NOT_APPLIED` and the banner shows.
- **No loop.** At most one automatic apply per tab per 60 s (`sessionStorage` key `rsipe.update-applied-at`). A worker that has not taken over after 5 s (`takeoverWaitMs`; in one phone run the takeover and the start of the new page took under 20 ms, see below; the worker stopped, or a rolled-back version does not know `APPLY_IF_ALONE`) gets the banner, and nothing is started again. A takeover after that still reloads the page.

When the worker took over but something started before the reload, the page does not reload. The banner shows, and the page reloads when it goes to the background and is safe, or at a tap.

The banner stays away for the first 6 s of a visible automatic apply (the 1 s bar, then the 5 s wait for the takeover), so it does not flash before the reload. The offline cache names and the clean-up on activate are unchanged, and the kept recipes (IndexedDB `rsipe-copies`, cache `rsipe-photos`) are not touched by an update ([Offline recipes](offline-recipes.md)).

Measured on an ASUS Zenfone 9 (Android 14, Chrome 158.0.8127.107, 15 Dec 2026, one run). The developer option "Stay awake" was on, so the screen stayed on. A new version waited behind the banner. The home key left the app. The page wrote the time of the apply into `sessionStorage` (`rsipe.update-applied-at`). A test script added a listener that logged when the page went hidden, and read both back when the app was open again 5 s later, with the new page's `performance.timeOrigin`. The page applied 1.8 s after it went hidden: the delay is 1 s, and the rest is not explained (Chrome slows the timers of hidden pages, but the run does not show that is the cause). The worker took over and the new page started within 19 ms of the apply. The phone's clock ran 0.86 s behind the PC's (read with `adb shell date`); with that corrected, the new page started about 3 s before the app was opened again. So the reload began while the app was in the background, long before Chrome freezes a hidden page ([Step timers](step-timers.md) says after 5 minutes, in some versions after 1). The new version was active, with no banner. Not measured: other phones, or a phone whose screen is off. Nothing is lost if a reload runs on return instead; the start animation shows once.

## Pull-to-refresh

The document scrolls, so a pull down from the top of a page makes Chrome on Android reload it. No page needs that to get fresh data (an update applies by itself, the lists load fresh, and a failed one loads again when the connection returns), and a reload loses what is only in memory. So some pages block it ([record 8 of App updates](../decisions/20261214-app-updates.md#8-which-pages-block-pull-to-refresh)):

| Page | Pull-to-refresh | Why |
|---|---|---|
| Start screen, Find, offers page, Statistics, recipe page, shopping list, week page | kept | read pages: a pull shows the newest data |
| Account, Settings, About, Delete account, Start times, Not found | kept | nothing unsaved; picks save at once |
| Scan a product, a scanned box | blocked | a typed barcode; a typed cooking time ([record 10 of App updates](../decisions/20261214-app-updates.md#10-does-the-page-of-a-scanned-box-block-the-pull-and-the-automatic-update)) |
| People | blocked | the invite form is lost |
| Groups, one group | blocked | the new-group name, the rename and the add-people forms are in memory |
| Cooking mode | blocked | it covers the whole page (no top bar) and is swipe-driven; a pull while scrolling up a long step restarts the app |
| Editor (new, edit, ingredients, steps) | blocked | the unsaved typing is lost (`RecipeEditor` is memory only) |
| Contributed variation (new, edit) | blocked | the form is in memory |
| Import | blocked | the pasted text or photo is lost, and an AI call may run |
| A finished import that opens | blocked | it builds the draft in memory |
| Food rules | blocked | a half-filled form |
| Swaps (admin), Ingredients (admin) | blocked | the add form and a swap or an ingredient being edited are in memory |
| Recipe page and week page, while a meal form is open | blocked | the typed days, people and servings are in memory |
| Week page, while the "+" sheet or a [ready item or note](day-entries.md) form is open | blocked | the typed text, day and number are in memory |
| Recipe page, while the [note](personal-notes.md) form is open | blocked | the typed text is in memory |
| Recipe page, while the [rating](ratings.md) sheet is open | blocked | the picked stars are in memory |
| [At home](at-home.md), while its Add or edit sheet is open | blocked | the picks, their counts and the typed search are in memory |
| Recipe page and week page, while the [Cooked](cooked-meals.md) sheet is open | blocked | the ticked people, the day and the packs to take off At home are in memory |
| Any page while the sign-in form shows | blocked | the code step is lost, and a new code costs one of the app's 10 mails a day |

One rule in `css/step-timers-and-cooking-mode.css`, `html:has(.cook, .sign-in-form, .no-pull-refresh) { overscroll-behavior-y: contain; }`, with the class `no-pull-refresh` on the `.page-top` of every other blocked page, on the meal form (`WeekMealForm`) while it is open in its [sheet](sheets.md), on the At home sheet (`AtHomeSheet`) around its body and foot, on the week page's "+" sheet (`WeekAddSheet`) and on the form of a ready item or note (`DayEntryForm`). `contain` stops the refresh and keeps the overscroll glow. A new page keeps the browser's pull until it gets the class. The same classes keep an automatic app update from reloading the page: a page with a form in memory needs the class for both. Chrome on Android takes the value from `html` (checked on a Zenfone 9 with a real pull, 2026-12-14).

## Files

- `src/RSipe.Client/wwwroot/js/update.js` (registration, the early window, `isSafeToReload`, `rsipe.update`), `tests/js/update.test.mjs`
- `src/RSipe.Client/wwwroot/index.html` (loads `update.js` after `app.js`; the "Preparing…" and "Updating…" captions), `src/RSipe.Client/wwwroot/css/app.css` (`.banner-notice`, `.update-region`, which caption shows)
- `src/RSipe.Client/Layout/UpdateBanner.razor`, `tests/RSipe.App.Tests/BrowserBarsTests.cs`
- `src/RSipe.Client/wwwroot/service-worker.published.js` (`SKIP_WAITING`, `APPLY_IF_ALONE`), `tests/js/service-worker.test.mjs`
- `src/RSipe.Client/Pages/GroupsPage.razor`, `src/RSipe.Client/Pages/GroupPage.razor`, `src/RSipe.Client/Pages/SwapsPage.razor` and every other page with `no-pull-refresh` (the table above), `src/RSipe.Client/wwwroot/css/step-timers-and-cooking-mode.css` (the pull-to-refresh rule), `tests/RSipe.App.Tests/PageMarkupRulesTests.cs` (the two scanning pages)
- `src/RSipe.Client/Resources/Strings.resx`, `src/RSipe.Client/Resources/Strings.nl.resx` (`UpdateBanner`, `UpdateBarUpdating`, `UpdateBarUpdated`)
- `src/RSipe.App/Hosting/ClientHostingExtensions.cs`, `tests/RSipe.App.Tests/ClientHostingTests.cs` (`Cache-Control` of the worker files)
