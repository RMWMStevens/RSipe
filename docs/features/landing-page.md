# Landing page

`https://rsipe.com/` says what RSipe is, how to put it on this device and why to use it, with pictures of it, in Dutch or English. It downloads the app in the background so its first start is fast. It is the only page that search engines may index. Requirements: R2, R1 to R9 of the install page, and R1 to R11 of the landing page with screenshots (project notes).

## What it shows

```mermaid
block-beta
    columns 1
    header["Logo, RSipe, Recipes for family and friends, one sentence on what it does"]
    view["The view for this device (below)"]
    invite["Not a member yet? Scroll down to learn more."]
    phones["Two pictures: the start screen and a recipe page"]
    reasons["Why use RSipe? Six reasons"]
    features["What it looks like: six cards, each a picture and a few lines"]
    themes["Dark or light: the start screen in both themes, side by side"]
    can["What you can do with it: six groups as a list, all in view"]
    join["Want to join?: the form, with a check question"]
    footer["Still being built, invite-only. The recipes and names in the pictures are made up."]
```

On a window of 56 rem or wider, the two pictures sit beside the text above them, and the reasons and cards form columns. The logo is decorative (`alt=""`) and is the 512 icon of the app (`/img/rsipe-logo-512.png`, outside the first download of `/app`), which the page's CSP allows as `img-src 'self'`.

The form is [join requests](join-requests.md#the-form). The top points down to it in words, not with a link, and no text link is left on the page: every anchor is a button. `js/join.js` shows the form, so without JavaScript it stays hidden and the top says to ask the person who runs RSipe.

The reasons are: recipes in one place with search, groups, food rules, offline use, Dutch and English, and no ads, trackers or password. The cards show cooking mode, amounts for any group, the food rules, the week plan, the shopping list and import. The list under them writes out what you can do with it in six groups, all in view, next to the tiles. The page says only what the app does, within its limits (for example, offline covers the recipes on the start screen): a change to one of these features checks the words here.

## The pictures

18 WebP files in `src/RSipe.App/wwwroot/img/landing/`, 9 per language, taken from the real app with made-up recipes and members by [`tools/landing-pictures/`](../../tools/landing-pictures/README.md). Per language, 8 show the app's dark theme, on a light and on a dark device, and one shows the start screen in light (`home-light`), next to the dark one under "Dark or light" ([record 9](../decisions/20261207-install-page.md#9-which-theme-do-the-landing-pages-pictures-show)).

- **The app's download and start:** they are outside `RSipe.Client`, so the service worker's list and the [download size](download-size.md) do not include them. All are `loading="lazy"`, so none holds the `load` event that starts the [pre-download](#pre-download). The installed app that opens `/` fetches none.
- **Size:** at most 70 KiB a picture and 300 KiB a language. `LandingPictureTests` checks that, and that each has an `alt` text, the file's own `width` and `height`, and the page's language.

**Take them again** when files in `src/RSipe.Client` that change the look changed since the last commit on `img/landing/`:

```bash
git diff --name-only $(git log -1 --format=%H -- src/RSipe.App/wwwroot/img/landing) HEAD -- src/RSipe.Client
```

When that lists a stylesheet or a page, run `node tools/landing-pictures/take-pictures.mjs` from the repo folder: one command that starts the app itself, takes all 18 pictures and cleans up after itself (the tool's README). A maintenance pass (`/rs:maintain`) does this.

## The four views

One small script picks the view that fits the device, before the first paint.

Android, once Chrome offers its install dialog:

```mermaid
block-beta
    columns 1
    install["Install RSipe (button)"]
    note["Puts RSipe on your home screen. No app store needed."]
    already["Already installed? Open RSipe (outlined button)"]
```

After the install, "Open RSipe" (a link to `/app/`) takes the place of the button, the note and the "Already installed?" line.

Android in other browsers, or when Chrome offers no dialog (for example because RSipe is installed already):

```mermaid
block-beta
    columns 1
    title["Put RSipe on your home screen"]
    step1["1. Tap the menu button (three dots) of your browser."]
    step2["2. Tap Add app to Home screen, Install app or Install and create shortcut. Not Create shortcut. In Firefox it is under More."]
    note["An icon with a small browser logo is only a shortcut: it opens a browser tab with the address bar. In Chrome, an Install button shows here instead."]
    already["Already installed? Open RSipe (outlined button)"]
```

iPhone and iPad, in Safari:

```mermaid
block-beta
    columns 1
    title["Put RSipe on your Home Screen"]
    step1["1. Tap the Share button. Don't see it? First tap the menu button next to the address bar, then Share."]
    step2["2. Scroll down and tap Add to Home Screen."]
    step3["3. Check that Open as Web App is on, then tap Add."]
    note["Opened this link inside another app? Open rsipe.com in Safari first."]
    already["Already on your Home Screen? Open RSipe from there."]
```

On an iPad, step 1 has no "Don't see it?" part, and step 2 reads "Tap View More or the More button (three dots), then Add to Home Screen". The steps use the words of Apple's own guides for iOS and iPadOS 26 and 27, in English and Dutch. The icons next to them are RSipe's own, not Apple's.

A PC, and any browser without JavaScript:

```mermaid
block-beta
    columns 1
    open["Open RSipe (button, a link to /app/)"]
    note["On a computer, RSipe just runs in your browser."]
    hint["Want it on your phone? Open rsipe.com on your phone."]
```

## How the view is picked

`js/landing.js` loads with a plain `<script>` in the head, so it runs before the browser draws the body. It sets attributes on `<html>`, and `css/landing.css` shows the view that matches them.

```mermaid
flowchart TD
    start["landing.js runs in the head"] --> standalone{"Opened as an installed app?"}
    standalone -- yes --> hash{"#join in the address?"}
    hash -- yes --> join["stay here: the header and the form show"]
    hash -- no --> app["location.replace to /app/"]
    standalone -- no --> ios{"iPhone, iPad or iPod in the user agent, or Macintosh with a touch screen?"}
    ios -- yes --> iosView["data-platform=ios: Home Screen steps; data-device=ipad on an iPad"]
    ios -- no --> android{"Android in the user agent?"}
    android -- yes --> menu["data-platform=android: menu steps"]
    menu --> event{"Chrome fires beforeinstallprompt"}
    event --> button["data-install=ready: Install button"]
    android -- no --> pc["No attribute: PC view"]
    nojs["No JavaScript"] --> pc
```

- **Installed app:** when `/` opens with `display-mode: standalone`, the script moves on to `/app/` with `location.replace`, so the page is not in the history. This covers a Home Screen icon that saved `/` instead of `/app/`. It sets `data-platform="installed"` first, which no view matches and which hides everything below the views, so only the header shows while `/app/` loads and no picture is fetched. With `#join` in the address it stays on this page, and the header and the [form](join-requests.md#the-form) show.
- **iPad:** Safari on an iPad asks for the desktop site and then says it is a Mac. A Mac has no touch screen, so `Macintosh` with `navigator.maxTouchPoints > 1` counts as an iPad.
- **Install button (Android only):** the script keeps Chrome's `beforeinstallprompt` event and shows the button. A tap calls `prompt()`. When the user accepts, or on `appinstalled`, `data-install="done"` shows "Open RSipe", and after a tap the focus moves to it. When the user dismisses the dialog, or it fails, the menu steps show again and the focus moves to their heading. On a PC the script leaves the event alone, so Chrome keeps its own install icon in the address bar.

On Android in Chrome, the menu steps show first, and the Install button takes their place when Chrome fires the event.

The warning about **Create shortcut** is there because a shortcut opens the page in a browser tab, with the address bar, and an installed app opens without it. A member who opens the app from a link or a bookmark gets the same advice in the app itself: see [Install banner](install-banner.md).

## Installing from `/`

`/` links the app's manifest (`/app/manifest.webmanifest`), so Chrome on Android offers to install the app from `/`. The manifest's `start_url` and `scope` stay `/app/`: the installed app opens `/app/`, and links to the rest of rsipe.com stay in the browser. `/` also links the app's 192 icon (`/app/icons/rsipe-logo-192.png`) as its icon and as `apple-touch-icon`.

## Pre-download

After `load`, the page registers the app's service worker, with the same script, scope and options as the app's own `js/update.js`. The worker then downloads and caches the app, so the first start of the app comes from the cache. When the app starts, its own `register()` finds this registration.

```mermaid
sequenceDiagram
    actor User
    participant Page as Page at /
    participant SW as App's service worker
    participant Server

    User->>Page: Open rsipe.com
    Page->>Server: GET /, /css/landing.css, /js/landing.js
    Note over Page: landing.js picks the view in the head
    alt Not an iPhone or iPad, and Data Saver off
        Page->>SW: On load: register /app/service-worker.js, scope /app/
        SW->>Server: GET service-worker-assets.js, then every app file
        SW->>SW: Cache them in offline-cache-{version}
    end
    User->>Page: Tap Open RSipe, or start the installed app later
    Page->>SW: GET /app/
    SW-->>Page: The app from the cache
```

- **Not on iPhone and iPad:** a Home Screen app there gets its own storage, so a download in Safari would be lost.
- **Not with Data Saver on** (`navigator.connection.saveData`).
- **A browser without service workers** skips it.
- **A failed registration** (for example the network gone) only writes a warning to the console. The app then downloads itself on its first start.

## How `/` is served

The page is two static files in `src/RSipe.App/wwwroot/`, without Blazor: `index.html` (English) and `index.nl.html` (Dutch). Both use `css/landing.css`, `js/landing.js` and, loaded with `defer`, `js/join.js`. A request for `/` is served in three steps:

1. `UseLandingPageLanguage` reads `Accept-Language` on a request for `/`. When the browser prefers Dutch, it rewrites the path to `/index.nl.html`.
2. Otherwise `UseDefaultFiles` rewrites `/` to `/index.html`.
3. `MapStaticAssets` sends the file, with `Cache-Control: no-cache`. The stylesheet and the script get the same.

The answer for `/` sends `Vary: Accept-Language`, so a cache keeps one copy per language. Each language has its own `ETag`.

## How the language is picked

Dutch wins when it has a higher quality (the `q=` value) than English, or the same quality and comes first. A region counts as its language: `nl-BE` is Dutch and `en-US` is English. A quality of 0 means "not wanted". Every other case gets English: a header without Dutch or English, a header that can't be read, or no header at all.

| `Accept-Language` | Page |
|---|---|
| `nl-NL` | Dutch |
| `nl-BE,en;q=0.9` | Dutch |
| `en;q=0.8, nl` | Dutch |
| `de-DE,nl;q=0.7,en;q=0.5` | Dutch |
| `en-US` | English |
| `en, nl` | English |
| `nl;q=0, en` | English |
| `de-DE` | English |
| none | English |

These are cases from `Root_ShowsTheBrowsersLanguage` in `tests/RSipe.App.Tests/LandingPageTests.cs`. The app at `/app` picks its language with the same rule, from `navigator.languages`, unless the device keeps a choice from the Settings page: see [Languages](languages.md#on-the-landing-page).

## Security and indexing

- The page's content security policy allows a script, a service worker, a manifest and calls to the site itself (for the form), and nothing inline. See [Security headers](security-headers.md).
- Only `/` may be indexed. Every other answer sends `X-Robots-Tag: noindex`, also `/index.html`, `/index.nl.html` and `/js/landing.js`. The security headers decide this on the path as the browser asked for it, before the rewrite.

## Colours and accessibility

The colours are those of the look "Calm", light or dark as the device asks (`prefers-color-scheme`); both palettes are variables at the top of `css/landing.css`. The name next to the logo is blue, the palette's `--brand` (`#1b5cc8` light, `#5b9dff` dark), not the `--accent` of the outlined button. `LandingStyleTests` calculates that every text pair has a contrast of at least 4.5:1 in both, and that the outlined button's text (4.5:1) and edge (3:1) keep theirs. See [Theme](theme.md). Buttons get a 3 px focus ring in the text colour and are at least 44 px high, and a hover look applies only where a hover exists (`@media (hover: hover)`), so it does not stick after a tap on a touch screen. A long press on a button selects no text and paints no grey tap box (`user-select`, `-webkit-tap-highlight-color` and `-webkit-touch-callout` on `.button`, as in the app: [record 1](../decisions/20261214-long-press.md#1-what-does-a-long-press-on-a-button-do)); Chrome and Firefox keep their menu on the "Open RSipe" link (CSS cannot stop it; the app's `app.js` does, the install page has no such script). The steps are an ordered list, and an icon next to a word is labelled for screen readers. Sizes are in `rem`, and a long word wraps, so the page still fits at 320 px wide and at 200% text size.

## Files

- `src/RSipe.App/Hosting/LandingPageExtensions.cs`
- `src/RSipe.App/wwwroot/index.html`, `src/RSipe.App/wwwroot/index.nl.html`
- `src/RSipe.App/wwwroot/css/landing.css`, `src/RSipe.App/wwwroot/js/landing.js`, `join.js`
- `src/RSipe.App/wwwroot/img/landing/`, `tools/landing-pictures/`
- `tests/RSipe.App.Tests/LandingPageTests.cs`, `LandingPictureTests.cs`, `LandingStyleTests.cs`, `tests/js/landing.test.mjs` (the view pick: iPhone, iPad, a Mac with a touch screen, Android, PC, the installed app)
