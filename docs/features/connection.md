# Connection state and "Not connected"

When the app has no connection to the API, it keeps running from its cache and says so: a "Not connected" notice each time the connection drops (it closes by itself after 8 s or with its Close button), then an icon next to the RSipe name in the top bar while the app is offline. A tap on the icon says what works offline and how many changes wait. Every server-only action is off while offline, with the reason ("This needs a connection."). Requirement: R10, the app's part. The notice fades in (200 ms; a slide would push the page down bit by bit): see [Motion](motion.md).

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

`ConnectionNotice` (in `MainLayout`) shows "Not connected" on each drop of the connection, inside a `role="status"` region that is always on the page, so a screen reader announces the text when it arrives; it closes by itself after 8 s or with its Close button. It does not close by itself while Close has the focus, and when Close leaves the page the focus goes to the notice's region. `ConnectionIcon` (next to the title link, placed by `AppTitle`) shows while `IsUnreachable` is true: a 44 px button with a text alternative, opening what works offline and how many changes wait, in a panel at most 28rem wide. When the connection returns while the icon has the focus or its panel is open, the panel closes with the icon and the focus moves to the title link, so a keyboard user does not lose their place. The start screen and the Find page draw again each time `ApiStatus` raises `Changed` and load their list again when its last try failed (see [Search and filters](search.md#failure) and [Find recipes](find.md)).

While offline, every server-only action is off with the reason. Whole server-only pages (Find, the week plan, groups, swaps, food rules, the admin pages, the scan and product pages, contributed variations, import, People), sign-in, and the reminder and invite settings show the reason instead of their content (`OfflineGate` or an early branch on `IsUnreachable`). Buttons on mixed pages (sign-out, delete account, share, pin, "Add to my recipes", add to week, delete, publish, the box photo, removing a variation or a photo import card, saving a week meal) are `aria-disabled` with a guard in their handler, and the reason note next to them. The "Who's eating" button is `aria-disabled` too, and its name carries the reason. The browser also stops clicks on `button[aria-disabled="true"]` and `input[aria-disabled="true"]` in `js/app.js`.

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
    Note over Notice: "Not connected", closes after 8 s or with Close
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

## On the server

When the app is stopped or restarting, Apache answers with `deploy/rsipe-fallback.html` and status 503: "RSipe is back in a moment", in Dutch and English. When the app hangs or crashes during a request, Apache answers 502 or 504, and Cloudflare shows its own error page instead. See [Deployment](deployment.md).

## Files

- `src/RSipe.Client/Services/ApiStatus.cs`, `src/RSipe.Client/Services/ApiCall.cs`
- `src/RSipe.Client/Layout/ConnectionNotice.razor`, `src/RSipe.Client/Layout/ConnectionIcon.razor`, `src/RSipe.Client/Layout/AppTitle.razor`, `src/RSipe.Client/Layout/MainLayout.razor`
- `src/RSipe.Client/Components/OfflineGate.razor`, `src/RSipe.Client/Components/EatingButton.razor`, `src/RSipe.Client/Components/PopupMenuBase.cs`
- `src/RSipe.Client/wwwroot/css/app.css` (`.connection-region`), `src/RSipe.Client/wwwroot/css/menus-and-settings.css` (`.connection-menu`), `src/RSipe.Client/wwwroot/css/motion.css`
- `src/RSipe.Client/wwwroot/js/app.js` (`rsipe.visibility`, the browser's online and offline events, `rsipe.storage`, `rsipe.focus`)
- `src/RSipe.Client/Services/BrowserStorage.cs`
- `src/RSipe.Client/Resources/Strings.resx`, `src/RSipe.Client/Resources/Strings.nl.resx` (`NotConnected`, `NeedsConnection`, `OfflineWorks`, `OfflineWaitingNone`)
- `deploy/rsipe-fallback.html`, `deploy/rsipe-com-ssl.conf`
