# Theme

The app has a dark and a light palette in each of its two looks. Each device picks on the [Settings page](settings.md): the **theme** (**Device**, the default, **Light** or **Dark**), the **look** (**Calm**, the default, or **Ink and yellow**), an **accent colour** and a **text size**. Device follows the phone's or computer's own setting, also when it changes while the app is open, such as dark mode at sunset. Every text pair has a contrast of at least 4.5:1, and every focus ring and field edge at least 3:1, as WCAG 2.2 AA asks.

## The palettes

The looks, the 16 palettes with their variables, the accent colours and the size variables are in [Looks, palettes and sizes](palettes.md). All palette colours are CSS variables at the top of `css/app.css`; the print palette is in [Printing](#printing).

## Choosing the theme

```mermaid
sequenceDiagram
    participant Page as Browser page
    participant JS as js/app.js (in the head)
    participant Store as localStorage
    participant Settings as SettingsPage.razor

    Page->>JS: Run app.js, before the body is drawn
    JS->>Store: Read rsipe.theme, rsipe.look, rsipe.accent, rsipe.textSize
    Store-->>JS: the kept picks, or nothing
    JS->>JS: No theme stored: dark device gives dark, else light
    JS->>Page: data-theme, data-look, data-accent, data-text on html, and the theme-color meta
    Note over Page: The static shell draws in that look and theme
    Note over Settings: After Blazor's first render, the choices show
    Settings->>JS: rsipe.theme.choice(), look(), accent(), textSize(), through [JSImport]
    Settings->>JS: rsipe.theme.choose("light"), on a pick
    JS->>Page: the attributes and theme-color, at once
    JS->>Store: Write the key (Device removes rsipe.theme)
```

1. **Before the first paint**, `js/app.js` reads the four keys from `localStorage`. For the theme: `light` or `dark`, or nothing for Device, which reads the `prefers-color-scheme` media query: dark on a dark device, light on a light one, and dark when the browser can't tell. It sets `data-theme` and `data-look` on `<html>`, `data-accent` for an accent that is not the look's own, `data-text` for Large or Larger, and the `theme-color` meta. It runs in the head, so the static shell and its start animation already draw in the right look. An unknown stored value counts as the default. A kept accent that the look does not offer shows the look's own colour and stays kept.
2. **While the app is open** with Device, a change of the media query applies at once, without a reload. With Light or Dark stored, it changes nothing.
3. **The Settings page** (`Pages/SettingsPage.razor`, at `/app/settings`) reads the choices after Blazor's first render, behind `Task.Yield()`, so the first render runs no JS call for them (see [Fast start](../fast-start.md)). It reads and changes them through `Services/BrowserTheme.cs`. The top bar has no theme button.
4. **A pick** on the page changes the app at once and is stored. Device removes the theme's key.
5. **Without `localStorage`** (blocked, or private mode), each read gives nothing, so the app shows the defaults and follows the device, and a pick lasts until the app closes. Each failed read or write logs a console warning.

The choices are per device, not per person. `tests/js/app-theme.test.mjs` runs `app.js` in a fake browser with Node (`node --test tests/js/*.test.mjs`) and checks these steps.

## Colours outside the variables

- **`theme-color`**, the colour of the phone's status bar: `index.html` holds Calm's dark `--bg`, `#101216`. `js/app.js` sets the `--bg` of the picked look and theme before the first paint and on each change. `ThemeTests` checks both files against `css/app.css`. On an ASUS Zenfone 9 with Chrome 158, the installed app's status bar follows the meta, at start and on a switch while the app is open (8 Dec 2026).
- **The manifest** (`manifest.webmanifest`) has `theme_color` and `background_color` `#101216`, Calm's dark `--bg`; `ThemeTests` checks them too. One manifest serves every device, and a manifest has no colours per theme, so Android's splash screen stays dark when the app opens light or in the other look.
- **The start animation** in `index.html` is SVG. It takes its palette colours from classes (`start-pan`, `start-pan-inside`, `start-hole`, `start-spiral`, `start-hand-line`), because an SVG attribute can't read a CSS variable and the content security policy allows no `style` attributes. The sauce, the herbs, the spoon, the hand's fill and the sleeve keep their own colours in the SVG.
- **The app icon** is the logo Roel picked: an R whose bowl is a spiral, `#161616` on `#F5C518` (yellow), 11.1:1. `tools/render-icons/` draws `logo.svg` into `icons/rsipe-logo-192.png` (the client's `wwwroot`, served under `/app/`) and into `rsipe-logo-512.png` and `rsipe-logo-maskable-512.png` (the server's `wwwroot/img/`, served at `/img/`, outside the first download of `/app`) ([README](../../tools/render-icons/README.md)). The manifest, the app's `index.html`, both pages of `/` and the shared recipe page (`SharePageRenderer`) link them, and every notification uses the 192 file (`service-worker.published.js`). Only the 192 file is in the service worker's cache, so the mark shows offline; the 512 files load only when a browser needs them. The [fallback page](connection.md#on-the-server) can load no file, so it holds the logo's shapes as SVG of its own; `FallbackPageTests` checks them against `logo.svg`. The root README starts with `docs/logo.svg`, which holds the same shapes at 96 x 96 with rounded corners, and `FallbackPageTests` checks those too. The top bar, the start screen's title line (with the bottom bar), the page at `/` and the shared page show the 192 or 512 file next to the name ("RSipe") as a decorative image (`alt=""`). The icon has the same colours everywhere. Contrast of the yellow tile on the top bar: 11.5:1 in dark Calm, 1.48:1 in light Calm (computed 22 Dec 2026). The light value is allowed: the image only decorates the name beside it, and a logo is exempt from the text contrast rule (WCAG 2.2, 1.4.3), and 1.4.11 covers only graphics needed to understand the content. Chrome on Android doesn't download an icon again while its URL stays the same, so a new icon needs new file names; an installed app then offers it under **⋮ → Review app update** ([Chrome](https://developer.chrome.com/blog/improvements-to-web-app-updates)). `AppIconTests` checks that every manifest icon is a PNG of the size it says, and that every icon the app's `index.html` and both pages of `/` link exists.
- **The page at `/`** follows the device. `src/RSipe.App/wwwroot/css/landing.css` holds its own light and dark palettes, those of the look "Calm" plus `--brand` for the name next to the logo (`#1b5cc8` light, `#5b9dff` dark). `LandingStyleTests` checks their contrast. See [Landing page](landing-page.md#colours-and-accessibility).
- **The shared recipe page** at `/r/{code}` follows the device and shows Calm with the blue accent, whatever the device picked: `src/RSipe.App/wwwroot/css/share.css` holds the light palette in `:root` and the dark one under `prefers-color-scheme: dark`, with the app's values (it can't read the app's variables). `ShareStyleTests` checks that they equal the app's, so change both together. See [Share links](share-links.md).
- **The fallback page** (`deploy/rsipe-fallback.html`, shown when the app is down) follows the device and shows Calm, whatever the device picked: its `<style>` holds a copy of the values, plus `--brand` for the name (`#1b5cc8` light, `#5b9dff` dark). `FallbackPageTests` checks that they equal the app's, so change both together, and the contrast of each pair. See [Connection](connection.md#on-the-server).
- **The diet and allergen row** uses no colour of its own: the icons and words are `--text`. On the shared page the chips have the soft fill `--soft` with `--on-soft` and no edge on screen; on paper they keep a thin edge. Colour carries no meaning there ([Diet and allergen icons](diet-and-allergen-icons.md)).

## Printing

On paper the theme does not apply. `css/print.css`, loaded with `media="print"`, sets every palette variable to ink on white (text `#161616`, muted `#5c5c5c`, rules `#8a8a8a`), in every look and theme alike. It sits in its own file, loaded for print only, so the screen never waits for it. `ThemeTests` reads it too and checks that it sets the same variables as the dark palette, and the contrast of its text on white. See [Printing](printing.md).

## How the CSS is built

- **CSS rules** use `var(--…)`, never a colour of their own, so every palette reaches every rule. The exceptions, among them the Ink notices, which set `--fill` and `--on-accent` themselves, are listed in [Looks, palettes and sizes](palettes.md#rules-for-new-css).
- **The focus ring** and **a long press on a control** (no text selection, no tap box, no browser menu) are on [Focus rings and long press](focus-and-long-press.md).
- **`color-scheme`** is `dark` in the dark block and `light` in the light block, so the browser draws its own parts, such as scroll bars, to match.

## Files

- `src/RSipe.Client/wwwroot/css/app.css` (the palettes), `src/RSipe.Client/wwwroot/css/print.css`; the focus and press rules are in [Focus rings and long press](focus-and-long-press.md#files)
- `src/RSipe.Client/wwwroot/js/app.js`
- `src/RSipe.Client/wwwroot/index.html`
- `src/RSipe.Client/Pages/SettingsPage.razor`
- `src/RSipe.Client/Services/BrowserTheme.cs`
- `src/RSipe.Client/Resources/Strings.resx`, `src/RSipe.Client/Resources/Strings.nl.resx`
- `src/RSipe.Client/wwwroot/manifest.webmanifest`
- `src/RSipe.Client/wwwroot/icons/`, `src/RSipe.App/wwwroot/img/`, `tools/render-icons/`
- `tests/RSipe.App.Tests/AppIconTests.cs`, `tests/RSipe.App.Tests/ThemeTests.cs`, `tests/js/app-theme.test.mjs`
- `deploy/rsipe-fallback.html`, `tests/RSipe.App.Tests/FallbackPageTests.cs`
