# App start

`/app` is the RSipe app: a Blazor WebAssembly PWA that can be installed on a phone. It starts from files cached on the device: a static shell shows at once, and the first screen draws from data cached on the device. The app measures its own start time and keeps the last five. Requirements: R3 and R6.

The target (R6): the median of 5 cached starts is under 0.5 s on a Pixel 9 Pro, with the app installed from Chrome.

## What the user sees

While .NET starts, the static shell shows the header and a start animation (no header on a phone kept as signed in with the [bottom bar](main-navigation.md#at-start)): a pan of sauce with a yellow pasta spiral and a few herbs, seen from above, with a hand stirring a spoon round and round, clockwise, and "Preparing…" ("Wordt bereid…") under it. The animation is centred across the window, with its middle at a third of the window height. It shows in the theme the device uses or the user picked: see [Theme](theme.md). After a reload for an update, the caption reads "Updating…" ("Wordt bijgewerkt…") instead: see [App updates](app-updates.md#what-the-user-sees).

```mermaid
block-beta
    columns 1
    header["RSipe"]
    space
    animation["Start animation: a spoon stirs a pan, clockwise"]
    caption["Preparing…"]
    space
    space
```

With "reduce motion" set in the system, the spoon and the sauce stand still, and the caption ("Preparing…" or "Updating…") fades out and in once every 1.6 s, in the brighter text colour. On Windows, **Settings → Accessibility → Visual effects → Animation effects** off counts as "reduce motion": Edge, Chrome and Firefox all read it.

The start screen, the recipe list, replaces it at Blazor's first render: see [Recipes](recipes.md#the-start-screen-app). "About this version", `/app/about`, opens from a button at the bottom of the [account page](accounts.md#the-app). The page needs no sign-in, so its address works signed out too. Its [back button](navigation.md#the-back-button) reads "‹ Back" and goes to the account page while someone is signed in (accessible name "Back to Account"), else to the start screen ("Back to Recipes"):

```mermaid
block-beta
    columns 4
    space header["RSipe"]:2 account["List and account buttons"]
    update["New version, tap to update"]:4
    retry["Not connected, while offline"]:4
    back["‹ Back"] title["About this version"]:3
    space appLabel["App version"] appValue["0.1.0+abc1234"] space
    space apiLabel["API version"] apiValue["0.1.0+abc1234 (from cache)"] space
    space startLabel["Start time"] startValue["n ms"] space
    space link["Start times (button)"]:2 space
```

Every app page sits in a column of at most 40rem (640 px) in the middle of the window, except the recipe page, cooking mode, Home, Find, the [offers page](offers.md), the admin's Ingredients, Swaps and People pages and the account, groups, one group, food rules, settings, week plan and shopping list pages, which are up to 72rem wide on a window of 840 x 480 px or more ([Wide layout](wide-layout.md)). The text is left-aligned (with the top bar, a title in a row with a back button is centred, see [Navigation](navigation.md#the-back-button)); on a phone the column is the full width. The wireframes on this page show the top bar; a signed-in member's phone has the [bottom bar](main-navigation.md) by default. The top bar has two columns: the logo and "RSipe" at the left (a link to the start screen from every page, see [Navigation](navigation.md#the-rsipe-link)), 16 px from the window's edge up to 74rem (on a phone that is where the page's content starts), and on a window wider than 74rem (1184 px without a classic scrollbar) at the left edge of the wide pages' 72rem column ([Wide layout](wide-layout.md)); and at the right the [week plan](week-plan.md) button, the [shopping list](shopping-list.md) button (a list icon) and the [account button](accounts.md#the-app) while someone is signed in (the theme and language choices are on the [Settings page](settings.md)), and show their words on a wide screen, 8 px from the window's edge up to 74rem and 8 px past the column's right edge on a wider window. The static shell's top bar has the same columns without the buttons, so "RSipe" stays in place when Blazor takes over. The banners span the full width, with their text and buttons in the same 72rem as the top bar.

- **Layout:** the three facts are rows of one card, each value at the end of its row.
- **App version:** the client's own build version.
- **API version:** from the [health check](health.md). Until the API answers, it shows the answer cached on the device with "(from cache)", or "unknown" when there is none.
- **Start time:** this start's time in ms, or "…" until it is recorded.
- The banners and the offline notice show only when they apply: see [App updates](app-updates.md) and [Connection state](connection.md).

The start-times page, `/app/start-times`:

```mermaid
block-beta
    columns 3
    space header["RSipe"] space
    back["‹ Back"] title["Last 5 start times"]:2
    space t1["1. n ms"] space
    space t2["2. n ms"] space
    space t3["3. n ms"] space
    space t4["4. n ms"] space
    space t5["5. n ms"] space
    space median["Median: n ms"] space
```

It lists the stored start times, oldest first, and their median. With none stored it shows "No start times yet." An unknown path under `/app/` shows the same "‹ Back" button at the top (its accessible name is "Back to Recipes"), and under it an icon, "This page does not exist." and a "Go to the recipes" button (`EmptyState`). Both pages go back to the start screen.

## How a cached start works

```mermaid
sequenceDiagram
    actor User
    participant Page as Browser page
    participant SW as Service worker
    participant JS as js/app.js
    participant NET as Blazor (.NET)
    participant API as /api/v1

    User->>Page: Open the installed app
    Page->>SW: GET /app/ (navigation)
    SW-->>Page: index.html from the cache
    Page->>SW: GET the stylesheets (one joined css/app.css in a published build), js/app.js and js/update.js, from the head (css/print.css is linked too, for print only, so it does not hold up the paint)
    SW-->>Page: Files from the cache
    Page->>JS: Run app.js, then update.js
    JS->>JS: Set html lang and the theme, listen for errors, register the service worker
    Note over Page: The static shell shows, with the start animation
    Page->>SW: GET _framework/blazor.webassembly.js
    SW-->>Page: From the cache
    Page->>NET: blazor.webassembly.js starts .NET
    NET->>SW: GET the other _framework files
    SW-->>NET: Files from the cache
    NET->>JS: rsipe.language(), through [JSImport]
    JS-->>NET: nl or en: .NET sets its culture
    NET->>JS: Read rsipe.apiVersion, rsipe.account and rsipe.recipes from localStorage, through [JSImport]
    JS-->>NET: The cached API version, member and recipe list, as plain text
    NET->>Page: First render of the start screen, with the cached list
    NET->>Page: performance.now(), through [JSImport]: the start time
    NET->>JS: Set html data-start-time, save the start time in rsipe.startTimes
    Note over NET: Task.Yield(): the browser can show the first screen
    NET-)API: GET /api/v1/recipes, /import/jobs, /health and /me, passed on by the worker
    API--)NET: The fresh list, and 200 with the version
    NET->>Page: Show the fresh list
```

1. **`js/app.js`** loads in the head of `wwwroot/index.html`, while the stylesheets load. It sets `<html lang>` before the first paint, so the caption under the start animation shows in the page language, and the theme, so the shell draws in the right colours (see [Theme](theme.md)). And it gives .NET what it can't reach itself: the language it picked (the choice kept on the device from the [Settings page](settings.md), else the browser's), `localStorage`, the theme and language choices, the foreground event, printing (see [Printing](printing.md)), full screen in cooking mode (see [Cooking mode](cooking-mode-gestures.md#what-the-cook-sees)), the install offer (see [Install banner](install-banner.md): it keeps Chrome's `beforeinstallprompt` event from the head), the history trail that lets a back button go back instead of pushing an entry, and the drop of an open popup menu's leftover entry after a reload (both in [History](history-after-a-save.md#history-entries)), and the browser menu: no menu on a link, a picture or a control (see [Focus rings and long press](focus-and-long-press.md)). **`js/update.js`** loads right after it: it registers the service worker, so that runs while .NET starts, and applies a new version (see [App updates](app-updates.md)). `app.js` also listens for errors and reports them, also a start where .NET fails to load; see [Client error reports](client-errors.md).
2. **The static shell** in `index.html` holds the header and the start animation, so they show before .NET starts. The animation is SVG moved by CSS animations in `css/app.css`, without script; its colours are in [Theme](theme.md). `css/app.css` also holds the palettes, the base styles, the header and the banners, so the shell draws from that one file; the other source files follow it in `index.html`, in cascade order (named in the Files list), and the publish joins the fifteen into the one `css/app.css` ([Download size](download-size.md)). A new file goes where its rules must win. The service worker caches the published `css/app.css` and `css/print.css`. Only `transform` and `opacity` animate, so the browser can run them apart from the main thread while .NET starts. The wrapper `.start` is placed from the top of the window with `position: absolute`, so the animation's middle sits at a third of the window height (in `svh`). The wrapper stays at least 5rem down, so it stays under the header in a short window. With "reduce motion" set in the system, the spoon stands still and the caption pulses. `MainLayout.razor` draws the same header and `main`, with the same classes and the same two columns in the header (and `AppTitle` draws the same "RSipe" link as the shell), so the page does not jump when Blazor replaces the shell at its first render. With the bottom bar and a device kept as signed in, the shell and the app both leave the header out.
3. **The service worker** has the scope `/app/`. A navigation inside the app gets the cached `index.html`, so a deep link also works offline. Other requests under `/app/` come from the cache, or from the network when a file is not cached. The worker passes requests outside `/app/`, such as `/api`, and every request other than a GET on to the network untouched, except one: a GET of a recipe's photo (`/api/v1/recipes/{id}/photos/{name}[/small]`) is answered from the photos kept for offline use, else from the network. The recipes kept for offline use are not in this cache: they are in IndexedDB, and their photos in the cache `rsipe-photos` ([Offline recipes](offline-recipes.md)).
4. **Blazor starts.** The methods that run at start are compiled ahead of time; see [Fast start](../fast-start.md#partial-aot). `Program.cs` first sets the culture from the language `app.js` picked; see [Languages](languages.md). Before its first render, `MainLayout` has `ApiStatus` read the cached API version and `AccountStore` the cached member, and the start screen has `RecipeListStore` read the cached recipe list and `InvitationStore` the [kept invitation count](group-invitation-notices.md#the-count-and-the-line), all as plain text through `[JSImport]`.
5. **The first render records the start time:** `performance.now()`, the time since navigation start. Every page records it (`RecordOnce`), so the start counts on whichever page the app starts (`PageMarkupRulesTests` checks each page). `StartTimeStore` keeps the last 5 in `localStorage`, under `rsipe.startTimes`, and sets `<html data-start-time>`: the start-time check in CI, the AOT recorder and the phone scripts read it there.
6. **After the first render,** each behind `Task.Yield()` so the browser can show the first screen first: `WideScreen` starts and measures the window, then the start screen fetches the recipe list (see [Recipes](recipes.md#the-start-screen-and-fast-start)) and the member's [imports](import-jobs.md), `ApiStatus` starts the health checks (see [Connection state](connection.md)), `MainLayout` starts `AccountRefresh`, which asks `GET /api/v1/me` who is signed in and asks again after a failure (see [Accounts](accounts.md#the-app)), the update banner subscribes (see [App updates](app-updates.md)), `StepTimerBar` reads the timers kept on the device (see [Step timers](step-timers.md)), `ShoppingButton` reads the stored shopping list (see [Shopping list](shopping-list.md)), and `FocusAfterStart` names the browser's tab and moves the focus to the page's title (see [Focus](focus-and-long-press.md#the-pages-title-and-the-tabs-name)).
7. **When the API answers**, the start screen shows the fresh list and keeps it for the next start, and `ApiStatus` stores the version.

What the worker caches and what the server does for `/app/`: [Service worker cache](service-worker.md).

## Install

`manifest.webmanifest` makes the app installable: name "RSipe", `start_url` and `scope` `/app/`, `display` `standalone`, and icons of 192 and 512 pixels, one of them maskable (the R logo; how they are made and their colours: [Theme](theme.md#colours-outside-the-variables)). The splash screen is the manifest's `background_color`, near-black, with the icon on it. The top bar shows the 192 icon at 28 px left of "RSipe", in the static shell of `index.html` and in `AppTitle.razor` alike, so nothing moves when Blazor takes over. With the bottom bar, the start screen's title line shows the logo instead ([Main navigation](main-navigation.md#the-bar-at-the-top)). The service worker caches the 192 PNG with the rest of the build's files, so the mark also shows offline. The two 512 icons are served from `/img/` (`src/RSipe.App/wwwroot/img/`), outside `/app/`: they are not in the first download or the service worker's cache, and load only when a browser asks for them (the install offer, the page at `/`, a share preview).

The size of the first download of `/app` is checked in CI: see [Download size](download-size.md).

## Files

- `src/RSipe.Client/wwwroot/index.html`, `src/RSipe.Client/wwwroot/css/app.css` and the fourteen files that follow it, in this order: `page-top-and-buttons.css`, `share-dialog-and-recipe-list.css`, `search-and-recipe-page.css`, `step-timers-and-cooking-mode.css`, `account-shopping-and-groups.css`, `editor-fields-and-notices.css`, `menus-and-settings.css`, `variations-and-food-rules.css`, `scan.css`, `navigation.css`, `motion.css`, `wide-layout.css`, `offers.css`, `statistics.css`; `src/RSipe.Client/wwwroot/css/print.css`, `src/RSipe.Client/wwwroot/js/app.js`, `src/RSipe.Client/wwwroot/js/update.js`
- `src/RSipe.Client/wwwroot/manifest.webmanifest`, `src/RSipe.Client/wwwroot/icons/` (the 192 icon), `src/RSipe.App/wwwroot/img/` (the two 512 icons)
- `src/RSipe.Client/Program.cs`, `src/RSipe.Client/App.razor`, `src/RSipe.Client/Layout/MainLayout.razor`, `src/RSipe.Client/Layout/AppTitle.razor`, `src/RSipe.Client/Layout/FocusAfterStart.razor`, `src/RSipe.Client/Layout/StepTimerBar.razor`
- `src/RSipe.Client/Pages/RecipeList.razor`, `src/RSipe.Client/Pages/About.razor`, `src/RSipe.Client/Pages/StartTimes.razor`, `src/RSipe.Client/Pages/NotFound.razor`, `src/RSipe.Client/Components/EmptyState.razor`
- `src/RSipe.Client/Services/StartTimeStore.cs`, `src/RSipe.Client/Services/BrowserStorage.cs`
- `src/RSipe.Lib/Statistics/Median.cs`
- `tests/RSipe.Lib.Tests/Statistics/MedianTests.cs`, `tests/RSipe.App.Tests/PageMarkupRulesTests.cs`
