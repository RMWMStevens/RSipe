# Retry banner

When the app can't reach the API, it keeps running from its cache and shows "Can't reach RSipe, retrying…" ("Kan RSipe niet bereiken, opnieuw proberen…"). The banner goes away as soon as the API answers again. Requirement: R10, the app's part. The banner fades in (200 ms; a slide would push the page down bit by bit): see [Motion](motion.md).

## How it works

`ApiStatus` is one service per app. It holds the last health answer and knows whether the API is reachable.

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Checking: First screen shown, with the cached version
    Checking --> Reachable: 200 with the health JSON
    Checking --> Unreachable: Any other result
    Reachable --> Checking: App back in the foreground
    Unreachable --> Unreachable: Wait 5 s, ask again, any other result
    Unreachable --> Reachable: 200 with the health JSON
    note right of Unreachable: The banner shows only here
```

- **When it checks:** at start, just after the first render: `MainLayout` calls `StartChecksAsync()` in `OnAfterRenderAsync`, and that waits for a `Task.Yield()` first. Then each time the app comes back to the foreground, because `js/app.js` then calls `OnVisibleAsync`.
- **What counts as reachable:** only a 200 with the health JSON. A network error, no answer within 10 s, another status or another body counts as unreachable. Apache's 503 page and Cloudflare's 502 page fail on their status. A 200 with another body, such as an HTML page, fails because it is not the health JSON. A 503 from the app itself, when its database is not ready, also counts as unreachable.
- **While unreachable,** it waits 5 s after each failed try, then asks again, until it gets that answer. One check runs at a time: a foreground event during the retry loop does nothing, because the loop is the check.
- **An unexpected error** in a check is logged to the browser console and counts as a failed try, so the loop keeps going.
- **On an answer,** it stores only the version, as plain text, in `localStorage` under `rsipe.apiVersion`. It stores nothing for a failed check, so a cached version stands for an answer that was ok. The next start reads it before its first render (`ReadCache()`), without JSON, and shows it until the API answers, marked "(from cache)".

`RetryBanner` shows the banner while `IsUnreachable` is true, inside a `role="status"` region that is always on the page, so a screen reader announces the text when it arrives. The banner and "About this version" draw again each time `ApiStatus` raises `Changed`; the start screen and the Find page then load their list again when its last try failed, and run a failed search again (see [Search and filters](search.md#failure) and [Find recipes](search.md#find-recipes)).

```mermaid
sequenceDiagram
    participant Status as ApiStatus
    participant API as /api/v1/health
    participant Banner as RetryBanner

    Note over API: The app on the server stops
    Status->>API: GET, the app is back in the foreground
    API-->>Status: 503 from Apache, with HTML
    Status->>Banner: Changed: unreachable
    Note over Banner: "Can't reach RSipe, retrying…"
    loop Wait 5 s, then ask again
        Status->>API: GET
        API-->>Status: 503, an error, or no answer in 10 s
    end
    Note over API: The app is back
    Status->>API: GET
    API-->>Status: 200 with the health JSON
    Status->>Status: Store the version in localStorage
    Status->>Banner: Changed: reachable
    Note over Banner: The banner goes away
```

## On the server

When the app is stopped or restarting, Apache answers with `deploy/rsipe-fallback.html` and status 503: "RSipe is back in a moment", in Dutch and English. When the app hangs or crashes during a request, Apache answers 502 or 504, and Cloudflare shows its own error page instead. See [Deployment](deployment.md).

## Files

- `src/RSipe.Client/Services/ApiStatus.cs`
- `src/RSipe.Client/Layout/RetryBanner.razor`, `src/RSipe.Client/Layout/MainLayout.razor`
- `src/RSipe.Client/wwwroot/js/app.js` (`rsipe.visibility`, `rsipe.storage`)
- `src/RSipe.Client/Services/BrowserStorage.cs`
- `src/RSipe.Client/Resources/Strings.resx`, `src/RSipe.Client/Resources/Strings.nl.resx` (`RetryBanner`)
- `deploy/rsipe-fallback.html`, `deploy/rsipe-com-ssl.conf`
