# Connection state and "Not connected"

When the app has no connection to the API, it keeps running from its cache and says so: a "Not connected" notice each time the connection drops (it closes after 8 s, with its Close button, or when the connection is back), then an icon next to the RSipe name in the top bar while the app is offline (with the [bottom bar](main-navigation.md), alone in a slim row at the top; cooking mode shows no header, so no icon). A tap on the icon says what works offline and how many changes wait. Actions that need the server are off while offline, with the reason ("This needs a connection."), which is also such a button's description (`aria-describedby`). Requirement: R10, the app's part. The notice fades in (200 ms; a slide would push the page down bit by bit): see [Motion](motion.md).

## How it works

`ApiStatus` is one service per app, the one connection state. It holds the last health answer and knows whether the API is reachable (`IsUnreachable`).

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Checking: First screen shown, with the cached version
    Checking --> Reachable: 200 with the health JSON
    Checking --> Unreachable: Any other result
    Reachable --> Checking: A failed call, app back in the foreground, or browser online
    Reachable --> Unreachable: The browser offline event
    Unreachable --> Unreachable: Wait 5 s, ask again, any other result
    Unreachable --> Reachable: 200 with the health JSON
    note right of Unreachable: The icon shows only here
```

- **When it checks:** at start, just after the first render: `MainLayout` calls `StartChecksAsync()` in `OnAfterRenderAsync`, and that waits for a `Task.Yield()` first. Then each time the app comes back to the foreground (`js/app.js` calls `OnVisibleAsync`), when the browser comes back online (`OnBrowserOnlineAsync`, which also ends the wait between two checks), and when a call reports a failure (`ReportFailedCall`, which starts the checks when none runs).
- **What marks it offline:** only a failed health check, and the browser's own `offline` event (`OnBrowserOfflineAsync`, at once, without waiting for a check).
- **A failed call only starts a check:** an API call with a network error, a time-out, or a 502, 503, 504 or Cloudflare's 520 to 527 or 530 (`ApiStatus.IsDown`), reported by `ApiCall` (a 4xx is an answer from the server and is not, and neither is a 503 with a problem body, which the app sends when a mail could not be sent), and a photo upload or photo import send with no answer or one of those statuses (these go through `js/photo.js` and have no time limit). So one slow or refused call on a healthy server does not mark the app offline. With a network that hangs, the notice comes up to 10 s after the failed call.
- **`Changed`:** the check after a failed call raises it only when the answer changes something. The checks at start, in the foreground and at the `online` event raise it on every answer, and failed loads then run again. So a load that fails on a healthy server keeps its retry schedule.
- **What counts as reachable:** only a 200 with the health JSON. A network error, no answer within 10 s, another status or another body counts as unreachable. Apache's 503 page and Cloudflare's 502 page fail on their status. A 200 with another body, such as an HTML page, fails because it is not the health JSON. A 503 from the app itself, when its database is not ready, also counts as unreachable. The browser's `online` event only asks the health; a captive portal's answer does not mark the app online.
- **While unreachable,** it waits 5 s after each failed try, then asks again, until it gets that answer. One check runs at a time: a foreground event during the retry loop does nothing, because the loop is the check.
- **An unexpected error** in a check is logged to the browser console and counts as a failed try, so the loop keeps going.
- **On an answer,** it stores only the version, as plain text, in `localStorage` under `rsipe.apiVersion`. It stores nothing for a failed check, so a cached version stands for an answer that was ok. The next start reads it before its first render (`ReadCache()`), without JSON, and shows it until the API answers, marked "(from cache)".

`ConnectionNotice` (in `MainLayout`) shows "Not connected" on each drop of the connection, inside a `role="status"` region that is always on the page, so a screen reader announces the text when it arrives; it closes by itself after 8 s or when the connection is back, or with its Close button. The 8 s do not close it while Close has the focus: when the 8 s have passed by then, it closes as the focus leaves Close. When Close leaves the page while it has the focus (a press, or the connection back), the focus goes to the notice's region. `ConnectionIcon` (next to the title link, placed by `AppTitle`) shows while `IsUnreachable` is true: a 44 px button with a text alternative, opening what works offline and how many changes wait, in a panel at most 28rem wide. When the connection returns while the icon has the focus or its panel is open, the panel closes with the icon and the focus moves to the title link (with the bottom bar: to Back, or to the Recipes tab on a page without Back), so a keyboard user does not lose their place. The start screen and the Find page draw again each time `ApiStatus` raises `Changed` and load their list again when its last try failed (see [Search and filters](search.md#failure) and [Find recipes](find.md)).

While offline, actions that need the server are off with the reason. Buttons on mixed pages (sign-out, delete account, share, pin, [History](recipe-history.md), "Add to my recipes", add to week, delete, publish, the package photo field, removing a saved photo, a variation or an import card, saving a week meal, saving or removing a [rating](ratings.md), [Cooked](cooked-meals.md) and its Save, OK on the note about a replaced ingredient) are `aria-disabled` with a guard in their handler, and the reason note next to them, which each names as its description (`aria-describedby`). The "Who's eating" button is `aria-disabled` too, and its name carries the reason. Typing and saving a recipe in the editor and picking its dish photo stay on, and so does deleting a new recipe the server never got: see [Offline drafts](offline-drafts.md). The browser also stops clicks on `button[aria-disabled="true"]` and `input[aria-disabled="true"]` in `js/app.js`.

```mermaid
sequenceDiagram
    participant Status as ApiStatus
    participant API as /api/v1/health
    participant Notice as ConnectionNotice
    participant Icon as ConnectionIcon

    Note over API: The app on the server stops
    Status->>API: GET, a call fails, or the browser goes offline
    API-->>Status: 503 from Apache, an error, or no answer
    Status->>Notice: Changed: unreachable
    Status->>Icon: Changed: unreachable
    Note over Notice: "Not connected", closes after 8 s, with Close, or when the connection is back
    Note over Icon: The icon shows
    loop Wait 5 s, then ask again
        Status->>API: GET
        API-->>Status: 503, an error, or no answer in 10 s
    end
    Note over API: The app is back
    Status->>API: GET
    API-->>Status: 200 with the health JSON
    Status->>Status: Store the version in localStorage
    Status->>Notice: Changed: reachable
    Status->>Icon: Changed: reachable
    Note over Icon: The icon goes away
```

## Calls to the API

The client's calls go through `ApiClient`, its own small client over the browser's `fetch`, so the first download holds no .NET `HttpClient` ([record 3 of Download size](../decisions/20261224-download-size.md#3-do-our-own-fetch-client-and-simd-off-go-in-too)). Photo sends, the device's copies and push go through their own scripts.

```mermaid
sequenceDiagram
    participant Api as An API class
    participant Client as ApiClient
    participant Script as rsipe.api in app.js
    Api->>Client: PostAsync(path, body)
    Client->>Script: send(call number, method, path, JSON)
    Script-->>Client: status, Content-Type, Retry-After, X-RSipe-Corrected, body
    Client-->>Api: ApiAnswer
    Note over Client,Script: At 30 s or a cancel: stop(call number)
```

- **The request:** the method, the address with its query and, only with a body, `Content-Type: application/json; charset=utf-8`. The browser adds the session cookie.
- **Time limit:** `ApiClient.Timeout`, 30 s, the whole call including the body: Apache cuts a request at 30 s. The health check, the recipe lists and the Me call cancel after 10 s. C# decides when a call stops; the script only stops it (`AbortController`).
- **No answer** (a network error) is a `NoAnswerException`; a time limit or a cancel is an `OperationCanceledException`. `ApiCall` turns both into `Failed` and starts a health check.
- **The reply** is one string: the status, the `Content-Type`, the `Retry-After`, the [`X-RSipe-Corrected`](search-api.md#api) header and the body, each on its own line. A wait is read from `Retry-After` only when it is a number of seconds.
- **In the tests,** `FakeFetch` puts a fake `HttpMessageHandler` behind `ApiClient`.

## Server-only pages

Find, the [offers page](offers.md), [Statistics](statistics.md), the week plan, the [At home page](at-home.md), groups, swaps, food rules, the admin pages, the product page, contributed variations, a photo read's draft, People, sign-in, the Link and Photo panels of [Import](import.md) and the offer block of a [recipe opened from the offers page](offers.md) wrap their content in `OfflineGate` ([record 13](../decisions/20261221-offline-use.md#13-what-happens-to-a-server-only-pages-content-when-the-connection-drops)).

- **While offline** it shows the reason and hides the content (`hidden`: no focus, no screen reader, no click). The content stays in the page, so what was typed is there when the connection returns. Where the gate hides a whole page, the reason is the page's empty state (`EmptyState`: an icon, the sentence and "Try again", which asks the health at once). Where it hides a part of a page (sign-in, Find, the Import panels, Settings, the recipe page's offer block), it is one line (`Inline`).
- **"Try again"** asks through `ApiStatus.TryAgainAsync`, which ends at the next health answer, also a failed one, so up to 10 s. While it runs, the button is `aria-disabled`: it keeps the focus, and a second press does nothing. After a failed answer a line under it says "Still no connection." ("Nog geen verbinding."), in a `role="status"` region, so a screen reader announces it. The next press takes the line away until its own answer.
- **When the connection returns** a page loads again what had failed (`OnBack`), also when it was opened offline. A form that had loaded is not read again, so it keeps its changes. Find loads through `RecipeSearchPage`, as above.
- **Removed, not hidden:** the scan page and the reminder and invite settings take their content out (`Remove`). The scanner holds the camera, and the settings read their state when they come back.
- **Focus:** a focus that was in the hidden content moves to the reason, and back when the content shows again, else to the page title (`rsipe.gate` in `js/app.js`). A dialog in the hidden content closes. A [sheet](sheets.md) closes too, and opens again with its typed text when the content shows.
- **Back online:** when a whole page's gate opens and nothing has the focus ("Try again" is gone), the page title takes it, or the Back link where the title takes no focus.
- **Calls:** the sign-in form does not ask whether its mail failed while offline.
- **Layout:** the wrapper takes no box (`.offline-gate` in `app.css`), so a CSS rule for a direct child of `main` names it too.

## On the server

When the app is stopped or restarting, Apache answers with `deploy/rsipe-fallback.html` and status 503: "RSipe is back in a moment", in Dutch and English. When the app hangs or crashes during a request, Apache answers 502 or 504, and Cloudflare shows its own error page instead. See [Deployment](deployment.md).

Who sees it: a visitor of `/` or of a shared recipe, and someone who opens `/app/` in a browser with no kept copy of the app (an earlier start or a visit to `/` keeps one). On a device that has the app, the service worker answers from the cache, so the app opens instead.

The page shows the logo, the name in blue, both sentences and a "Try again" button on a card, in the look Calm, light or dark as the device asks. The button is a link to the address the visitor asked for. The page loads nothing while the app is down: it has no script, the logo is SVG in the page, and the style is one `<style>` block, which the page's policy allows by its SHA-256 hash (see [Security headers](security-headers.md#the-fallback-page)). A change to that block needs the new hash in `deploy/rsipe-com-ssl.conf` and `deploy/tests/test-apache.sh`; `FallbackPageTests` says which. It also checks the colours against `css/app.css`, their contrast and that the page loads nothing.

A deploy does not install the page. After a change, copy it by hand to `/home/rsipe/public_html/rsipe-fallback.html`, owned by `rsipe`, mode 0644. When the style changed, install the Apache file first ([Only Cloudflare](only-cloudflare.md) has the block): with only one of the two new, the page shows its text without style.

## Files

- `src/RSipe.Client/Services/ApiStatus.cs`, `src/RSipe.Client/Services/ApiCall.cs`
- The client: `src/RSipe.Client/Services/ApiClient.cs`, `ApiAnswer.cs`, `IBrowserFetch.cs`, `BrowserFetch.cs`, `NoAnswerException.cs`, `src/RSipe.Client/wwwroot/js/app.js` (`rsipe.api`); the tests: `tests/RSipe.App.Tests/ApiClientTests.cs`, `Support/FakeFetch.cs`, `tests/js/app-api.test.mjs`
- `src/RSipe.Client/Layout/ConnectionNotice.razor`, `src/RSipe.Client/Layout/ConnectionIcon.razor`, `src/RSipe.Client/Layout/AppTitle.razor`, `src/RSipe.Client/Layout/MainLayout.razor`
- `src/RSipe.Client/Components/OfflineGate.razor`, `src/RSipe.Client/Components/EmptyState.razor`, `src/RSipe.Client/Components/EatingButton.razor`, `src/RSipe.Client/Components/PopupMenuBase.cs`
- `src/RSipe.Client/wwwroot/css/app.css` (`.connection-region`, `.offline-gate`), `src/RSipe.Client/wwwroot/css/menus-and-settings.css` (`.connection-menu`), `src/RSipe.Client/wwwroot/css/motion.css`
- `src/RSipe.Client/wwwroot/js/app.js` (`rsipe.visibility`, the browser's online and offline events, `rsipe.gate`, `rsipe.storage`, `rsipe.focus`), `tests/js/app-offline-gate.test.mjs`, `tests/js/app-connection.test.mjs`
- `src/RSipe.Client/Services/BrowserStorage.cs`
- `src/RSipe.Client/Resources/Strings.resx`, `src/RSipe.Client/Resources/Strings.nl.resx` (`NotConnected`, `NeedsConnection`, `StillNoConnection`, `OfflineWorks`, `OfflineWaiting*`)
- `tests/RSipe.App.Tests/ApiStatusConnectionTests.cs` (the two tests of the wait between checks run on a clock that stands still, so only the early check ends it), `tests/RSipe.App.Tests/OfflineActionsMarkupTests.cs`
- `deploy/rsipe-fallback.html`, `deploy/rsipe-com-ssl.conf`, `tests/RSipe.App.Tests/FallbackPageTests.cs`
