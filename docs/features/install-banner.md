# Install banner

On an Android phone, in a browser tab, the app shows a banner that offers to install it: an installed app opens without the browser's address bar and toolbars. The install page at `/` does the same for a visitor ([Landing page](landing-page.md)); the banner is for a member who opens `/app/` from a link or a bookmark and never sees that page. Requirement: R5 of "App without browser toolbars" (project notes). [Record 7](../decisions/20261207-install-page.md#7-does-the-app-offer-to-install-itself) holds the decision.

## What the member sees

```mermaid
block-beta
    columns 1
    menu["Use RSipe as an app: browser menu, then Install app.   (i)   (x)"]
    prompt["Install RSipe to use it as an app, without the browser bars.   [Install]   (x)"]
```

The first line is the banner in a browser that has no install dialog for the page (Firefox). The second is Chrome, which sends the `beforeinstallprompt` event: the Install button opens Chrome's own dialog. The banner sits under the app header and the update banner, over the full width, in the colours of the update banner ([Looks and palettes](palettes.md)). Close (a round 44 px button, "Close" for a screen reader) hides it for good on that device.

## When it shows

`rsipe.install.subscribe` in `js/app.js` answers with the offer: none, the menu text or the Install button. All of these must hold for a banner:

- the user agent has `Android` (a phone or tablet; on a PC the browser has its own install icon, and an iPhone has no install dialog);
- `display-mode: browser`: never in the installed app (`standalone`, `minimal-ui` or `fullscreen`);
- the member did not press Close or install the app on this device (`rsipe.install-closed` in `localStorage`; accepting Chrome's dialog and the browser's `appinstalled` event set it too). Close also holds in memory, so it works until the page reloads when the browser blocks storage.

```mermaid
sequenceDiagram
    participant Page as js/app.js (head)
    participant Banner as InstallBanner
    participant Browser

    Browser->>Page: beforeinstallprompt (Chrome, early)
    Page->>Page: preventDefault, keep the event
    Note over Banner: first render, then Task.Yield
    Banner->>Page: install.subscribe(reference)
    Page-->>Banner: "prompt" or "menu" or ""
    Banner->>Page: tap Install: install.prompt()
    Page->>Browser: event.prompt()
    Browser-->>Page: userChoice: accepted or dismissed
    Page-->>Banner: OnInstallOffer(""): accepted, closed for good
    Page-->>Banner: OnInstallOffer("menu"): dismissed, the event works once
    Browser->>Page: appinstalled
    Page-->>Banner: OnInstallOffer(""): closed for good
```

- **The event is kept from the head,** because Chrome sends it early, before the banner exists. `preventDefault()` holds back Chrome's own mini bar, so the banner is the only offer.
- **After the first render:** the banner subscribes after a `Task.Yield()`, as the update banner does ([Fast start](../fast-start.md)), so it adds nothing to the start, and no banner is in the first paint. The first JS call with new argument types is slow on a phone.
- **Changes reach the banner** through `OnInstallOffer(offer)`, which `js/app.js` calls when the event arrives after the banner showed, after a tap on Install, on `appinstalled` and on Close.
- **A browser tab on a phone that has the app installed:** a browser that sends no `beforeinstallprompt` for an installed app (not measured) shows the menu text, which then names an Install item that may not be there. The member can close the banner for good.
- **The region is always in the page** (`role="status"`), so a screen reader announces the text when it arrives. It also takes the focus when the button that had it goes (Close, or Install after its dialog), so the focus does not fall back to the top of the page; the next Tab goes on from the banner's place in the page.

## Words

English and Dutch, in the two resource files (`InstallBannerPrompt`, `InstallBannerMenu`, `InstallBannerInstall`; the close button uses the shared `Close`). The menu text is short: "Use RSipe as an app: browser menu, then Install app." An (i) beside it adds that some browsers call the item "Add app to Home screen" and that the app has no browser bars ([Short texts and the info button](info-button.md)). The install page has the full list (Firefox's **More**, **Install and create shortcut**, the warning against **Create shortcut**).

## Files

- `src/RSipe.Client/Layout/InstallBanner.razor`, `src/RSipe.Client/Layout/MainLayout.razor`, `src/RSipe.Client/wwwroot/js/app.js` (`rsipe.install`), `src/RSipe.Client/wwwroot/css/app.css` (`.banner-install`, `.install-region`; the banners stay in `app.css`, with the start animation)
- `src/RSipe.Client/Resources/Strings.resx`, `src/RSipe.Client/Resources/Strings.nl.resx`
- `tests/js/app-fullscreen-install.test.mjs`, `tests/RSipe.App.Tests/BrowserBarsTests.cs`
