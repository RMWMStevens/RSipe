# Theme

The app has a dark and a light palette. Each device picks one of three choices on the [Settings page](settings.md): **Same as device** (the default), **Light** or **Dark**. Same as device follows the phone's or computer's own setting, also when it changes while the app is open, such as dark mode at sunset. Both palettes use the blue accent on neutral greys. Every text pair has a contrast of at least 4.5:1, and every focus ring and edge at least 3:1, as WCAG 2.2 AA asks.

## The palettes

All palette colours are CSS variables at the top of `css/app.css` (the print palette is in [Printing](#printing)): the dark palette in the `:root` block, and the light palette in a `:root[data-theme="light"]` block that sets the same variables. Contrast is by the WCAG formula.

| Variable | Dark | Light | Used for | Contrast, dark / light |
|---|---|---|---|---|
| `--bg` | `#161616` | `#efefef` | the page background, and the hole in the pan's handle | |
| `--panel` | `#232323` | `#f8f8f8` | the top bar, recipe cards, tiles, steps, fields, the sort menu, the filters popover, the pinned cards, the timers bar, the filter chips, the account facts, the account, People and invite cards, the rows of the cooking mode overview and the disc of its swipe hint, the loading cards and the recipe photo's place | |
| `--border` | `#333333` | `#d6d6d6` | the line under the top bar, the line above the timers bar, the lines between ingredients, the lines between the shopping list's recipes and lines and the left edge of a line's breakdown, a recipe card and a pinned card under the mouse, the suggestion list, the track of the cooking mode progress bar, and the loading shapes | |
| `--text` | `#ececec` | `#161616` | text, the words of the back buttons, the icons of the shopping list button, the account button, the search button and the Filters button, and the arrows of the cooking mode swipe hint | 15.3 / 15.7 on `--bg`, 13.3 / 17.0 on `--panel` |
| `--muted` | `#a3a3a3` | `#5c5c5c` | "(from cache)", "Preparing…", notes, a card's details, field hints, placeholders, the search icon in the search box, the recipe count above the list, the "Pinned" heading, the sort menu's title, "Now light" and "Now English" on the Settings page, the shopping list's section headings, the "don't like" word of a food rule, and in cooking mode the Prep/Cook label, a row's timer state and a ticked ingredient | 7.2 / 5.8 on `--bg`, 6.2 / 6.3 on `--panel`, 5.7 / 5.4 on `--selected` |
| `--accent` | `#5b9dff` | `#1b5cc8` | "RSipe" in the top bar, links, buttons, step numbers, the update banner, the install banner and the import banner, the edge of the open ingredient form, the bar on the active suggestion, the checked radio button, the count on the shopping list button, the edge of a picked filter choice or tab and of the search button and the Filters button when a filter is on or its box or popover is open, and of the sort button while its menu is open, the edge and icon of the "+", Edit and More buttons on a recipe page, the edge and pulse ring of a pill that leads to Make it and the pin after a pinned recipe's name, the filter count's background, the coloured part of the ready-in slider and its handles, and in cooking mode the progress bar, the ingredient checkboxes and the current step's number | 6.6 / 5.4 on `--bg`, 5.8 / 5.8 on `--panel` |
| `--accent-hover` | `#8ab8ff` | `#154a9e` | a link under the mouse | 8.9 / 7.3 on `--bg` |
| `--on-accent` | `#161616` | `#f8f8f8` | text and the focus ring on the update banner, the text, the Install button's edge and text and the focus rings on the install banner, the text, the close icon and its focus ring on the import banner, the text of a primary button, the count on the shopping list button and the filter count on the Filters button, and the current step's number in cooking mode | 6.6 / 5.8 on `--accent` |
| `--focus` | `#ececec` | `#161616` | the focus ring | 15.3 / 15.7 on `--bg`, 9.2 / 14.9 on `--warning-bg` |
| `--warning`, `--warning-bg` | `#ffe8a3` on `#4a3b10` | `#4a3b10` on `#ffe8a3` | the retry banner, the error bar with its "Reload" link, every `.notice-warning` box (for example the editor's notices and the food rules notice), and the food rules block with its edge | 9.0 / 9.0 |
| `--edge` | `#8a8a8a` | `#767676` | the edges of fields, round buttons, back buttons, type buttons, filter choices and chips, the search button and the Filters button, the sort button, the uncoloured part of the ready-in slider's track, the source badge, the sort menu, the filters popover, and in cooking mode the edge of the progress bar and the ring of the swipe hint | 5.2 / 4.0 on `--bg`, 4.6 / 4.3 on `--panel`, 4.9 / 4.1 on `--field` |
| `--field` | `#1c1c1c` | `#f3f3f3` | fields inside a card, the open ingredient form | `--text` 14.4 / 16.3, `--muted` 6.8 / 6.0, `--accent` 6.3 / 5.5 on it |
| `--selected` | `#1d2a40` | `#dbe7fb` | a picked type button, filter choice or tab (the variation tabs, and Link and Text on the Import page), the search button and the Filters button when a filter is on or its box or popover is open, the sort button while its menu is open, the checked sort option, the More button while its menu is open, the tile of a pinned card without a photo, the active suggestion, the checked choice on the Settings page, and the account button on the account pages and the shopping list button on the shopping page | `--text` 12.2 / 14.5 on it; its `--accent` edge 5.3 / 4.9 |
| `--draft` | `#e8c37a` | `#7a5400` | the "Draft" badge, the "Waiting" badge on the People page, and the "Check this line" mark of an imported line (text and icon, no edge) | 9.4 / 6.4 on `--panel`, 10.8 / 5.9 on `--bg` |
| `--danger`, `--on-danger` | `#ff8f80`, `#161616` | `#b42318`, `#f8f8f8` | field errors (with an icon), "Delete", and for the food rules the "avoid" word, the strike-through line, "Leave out" in cooking mode and the "Breaks your food rules" mark of a card | 8.2 / 5.7 on `--bg`, 7.1 / 6.2 on `--panel`, 7.7 / 5.9 on `--field`, 5.7 / 4.5 on `--border` (a card under the mouse); `--on-danger` 8.2 / 6.2 on `--danger` |
| `--swap` | `#5fd4b4` | `#0b6655` | a name a variation swapped into a step, with a dotted underline, and the edge of a variation's own step in the editor | 9.96 / 6.00 on `--bg`, 8.65 / 6.49 on `--panel`, 9.38 / 6.21 on `--field`, 7.93 / 5.53 on `--selected` (computed 9 Dec 2026) |
| `--code-green`, `--code-orange`, `--code-yellow`, `--code-purple` | `#6fd68a`, `#ffa45c`, `#f2cc4a`, `#c9a8ff` | `#17692f`, `#a04200`, `#755000`, `#6a3fb5` | the icon of a variation's code: green for Vegan and Vegetarian, orange for Spicy, yellow for Gluten free, purple for Dairy free (Other uses `--muted`). The icon's shape and the name carry the meaning, never the colour alone | lowest ratio on `--bg`, `--panel`, `--field` and `--selected`, dark / light: green 8.00 / 5.43, orange 7.35 / 5.14, yellow 9.27 / 5.80, purple 7.22 / 5.63 (computed 9 Dec 2026; `ThemeTests` guards at least 4.5 on all four) |
| `--pan`, `--pan-inside` | `#3d3d3d`, `#292929` | `#bdbdbd`, `#cfcfcf` | the pan in the start animation | shapes only |
| `--hand-line` | `#b9b2a8` | `#8c8478` | the outline of the hand in the start animation | shapes only |
| `--spiral` | `#f2c14e` | the same | the spiral in the start animation, at opacity 0.9 | 3.5 on the sauce, as drawn |
| `--shadow` | `rgba(0, 0, 0, 0.5)` | `rgba(0, 0, 0, 0.15)` | the shadow above the error bar and under the sort menu and the filters popover | shapes only |
| `--backdrop` | `rgba(0, 0, 0, 0.6)` | `rgba(0, 0, 0, 0.6)` | the dimmed page behind the share and delete dialogs | shapes only |
| `--pulse-faintest` | `0.55` | `0.65` | how far "Preparing…" fades under "reduce motion" | see below |

The "check" word of a food rule is `--warning` on the page and on `--panel` (14.9 / 9.5 on `--bg`, 13.0 / 10.3 on `--panel`). A recipe card under the mouse and the suggestion list have `--border` behind them: text 10.7 / 12.5, muted text 5.0 / 4.6, the "Draft" badge 7.5 / 4.7, and "+ New ingredient" in `--accent-hover` 6.2 / 5.8 (7.1 / 6.7 when it is the active suggestion). A picked type button also shows a check mark and bold text, and the "Draft" badge is text, so no meaning rests on colour alone.

- `#5b9dff` as text is 2.4:1 on `#efefef`, so the light palette uses `#1b5cc8`: the same hue, darker.
- The spiral is golden yellow, a colour of its own and not the accent, so the pan still looks like food. It sits on the sauce (`#9a4423`), not on the page, so one value fits both palettes: `--spiral` is set only in the dark block. At opacity 0.9 it shows as `#e9b54a` on the sauce, 3.5:1. The accent blue at the same opacity would be 2.1:1 (dark accent) and 1.0:1 (light accent), so the spiral does not use it.
- With "reduce motion", "Preparing…" pulses in `--text` down to `--pulse-faintest`. At its faintest that is 5.4:1 on `--bg` in dark and 5.3:1 in light. At 0.55, the light palette would give 3.8:1.

`tests/RSipe.App.Tests/ThemeTests.cs` checks, on every build in CI, that the light block sets every variable of the dark one except `--spiral`, that each text pair, focus ring and edge has its minimum contrast in both palettes, and that the spiral, as drawn on the sauce, has at least 3:1. A new variable without a light value fails that test.

## Choosing the theme

```mermaid
sequenceDiagram
    participant Page as Browser page
    participant JS as js/app.js (in the head)
    participant Store as localStorage
    participant Settings as SettingsPage.razor

    Page->>JS: Run app.js, before the body is drawn
    JS->>Store: Read rsipe.theme
    Store-->>JS: light, dark, or nothing (Same as device)
    JS->>JS: Nothing stored: dark device gives dark, else light
    JS->>Page: data-theme on html, and the theme-color meta
    Note over Page: The static shell draws in that theme
    Note over Settings: After Blazor's first render, the choices show
    Settings->>JS: rsipe.theme.choice(), through [JSImport]
    Settings->>JS: rsipe.theme.choose("light"), on a pick
    JS->>Page: data-theme and theme-color, at once
    JS->>Store: Write rsipe.theme, or remove it for Same as device
```

1. **Before the first paint**, `js/app.js` reads `rsipe.theme` from `localStorage`: `light` or `dark`, or nothing for Same as device. For Same as device it reads the `prefers-color-scheme` media query: dark on a dark device, light on a light one, and dark when the browser can't tell. It sets `data-theme="light"` or `"dark"` on `<html>`, and the `theme-color` meta. It runs in the head, so the static shell and its start animation already draw in the right theme.
2. **While the app is open** with Same as device, a change of the media query applies at once, without a reload. With Light or Dark stored, it changes nothing.
3. **The Settings page** (`Pages/SettingsPage.razor`, at `/app/settings`) reads the choice after Blazor's first render, behind `Task.Yield()`, so the first render runs no JS call for it (see [Fast start](../fast-start.md)). It reads and changes the choice through `Services/BrowserTheme.cs`. The top bar has no theme button.
4. **A pick** on the page calls `rsipe.theme.choose`: the theme changes at once, and the choice is stored. Same as device removes the key.
5. **Without `localStorage`** (blocked, or private mode), each read gives nothing, so the app follows the device, and a pick lasts until the app closes. Each failed read or write logs a console warning.

The choice is per device, not per person. `tests/js/app-theme.test.mjs` runs `app.js` in a fake browser with Node (`node --test tests/js/*.test.mjs`) and checks these steps: the theme per stored choice and device, following the device, a pick, and a browser without `localStorage`.

## On the Settings page

The Theme fieldset of the [Settings page](settings.md) is a group of three radio buttons in a fieldset titled "Theme": Same as device, Light and Dark.

- **Pick:** a tap or a click, or the arrow keys, apply the choice at once and store it; the page stays open. Each arrow step applies, so a keyboard user can go from Same as device to Dark.
- **Same as device** says what it gives now, "Now light" or "Now dark", read when the page opens. A pick in another window of the app reaches this window at its next start: `app.js` doesn't listen for changes to `localStorage`.
- **Sizes:** each choice is at least 48 px high. The radio buttons get the 3 px focus ring.

## Colours outside the variables

- **`theme-color`**, the colour of the phone's status bar: `index.html` holds the dark `--panel`, `#232323`. `js/app.js` sets `#232323` or `#f8f8f8`, the `--panel` of each palette, before the first paint and on each change. `ThemeTests` checks both files against `css/app.css`. On an ASUS Zenfone 9 with Chrome 158, the installed app's status bar follows the meta, at start and on a switch while the app is open (8 Dec 2026).
- **The manifest** (`manifest.webmanifest`) has `theme_color` `#232323` and `background_color` `#161616`, the dark `--panel` and `--bg`; `ThemeTests` checks them too. One manifest serves every device, and a manifest has no colours per theme, so Android's splash screen stays dark when the app opens light.
- **The start animation** in `index.html` is SVG. It takes its palette colours from classes (`start-pan`, `start-pan-inside`, `start-hole`, `start-spiral`, `start-hand-line`), because an SVG attribute can't read a CSS variable and the content security policy allows no `style` attributes. The sauce, the herbs, the spoon, the hand's fill and the sleeve keep their own colours in the SVG.
- **The app icon** is the logo Roel picked: an R whose bowl is a spiral, `#161616` on `#F5C518` (yellow), 11.1:1. `tools/render-icons/` draws `logo.svg` into `icons/rsipe-logo-192.png`, `rsipe-logo-512.png` and `rsipe-logo-maskable-512.png` ([README](../../tools/render-icons/README.md)). The manifest, the app's `index.html`, both pages of `/` and the shared recipe page (`SharePageRenderer`) link them, and the top bar, the page at `/` and the shared page show the 192 or 512 file next to the name ("RSipe") as a decorative image (`alt=""`). The icon has the same colours in both themes. Contrast of the yellow tile: 11.1:1 on the splash `#161616`, 9.64:1 on the dark top bar `#232323`, 1.53:1 on the light top bar `#f8f8f8`. The light value is allowed: the image only decorates the name beside it, and a logo is exempt from the text contrast rule (WCAG 2.2, 1.4.3), and 1.4.11 covers only graphics needed to understand the content. The accent stays blue. Chrome on Android doesn't download an icon again while its URL stays the same, so a new icon needs new file names; an installed app then offers it under **⋮ → Review app update** ([Chrome](https://developer.chrome.com/blog/improvements-to-web-app-updates)). `AppIconTests` checks that every manifest icon is a PNG of the size it says, and that every icon the app's `index.html` and both pages of `/` link exists.
- **The page at `/`** is dark only. It uses the dark palette, with fixed values in its own stylesheet, `src/RSipe.App/wwwroot/css/landing.css`. Change both together. See [Landing page](landing-page.md#colours-and-accessibility).
- **The shared recipe page** at `/r/{code}` follows the device: `src/RSipe.App/wwwroot/css/share.css` holds the light palette in `:root` and the dark one under `prefers-color-scheme: dark`, with the app's values (it can't read the app's variables). `ShareStyleTests` checks that they equal the app's in both themes, so change both together. See [Share links](share-links.md).

- **The diet and allergen row** uses no colour of its own: the icons and words are `--text` and the chip edge is `--edge` (3:1 or more on `--bg` and `--panel`, checked above). On the shared page the edge is `--muted`. Colour carries no meaning there ([Diet and allergen icons](diet-and-allergen-icons.md)).

## Printing

On paper the theme does not apply. `css/print.css`, loaded with `media="print"`, sets every variable above to ink on white (text `#161616`, muted `#5c5c5c`, rules `#8a8a8a`), in the dark, the light and the device theme alike. It sits in its own file, loaded for print only, so the screen never waits for it. `ThemeTests` reads it too and checks that it sets the same variables as the dark palette, and the contrast of its text on white. See [Printing](printing.md).

## How the CSS is built

- **CSS rules** use `var(--…)`, never a colour of their own, so both palettes reach every rule. A new rule does the same, and a new variable gets a value in both blocks (except a dark-only one such as `--spiral`) and in the print palette in `css/print.css`.
- **The focus ring** is 3 px in `--focus`: 3 px outside a link or a button, 2 px outside a field or a radio button, and 1 px outside the shopping list button and the account button, which sit 4 px under the top of the window. On the update banner it sits 6 px inside, in `--on-accent`: the banner spans the full width, so a ring outside it would run off the window. The import banner's close button has a 3 px ring, 5 px inside, in `--on-accent`.
- **A long press on a control** selects nothing, paints no tap box and opens no browser menu ([record 1](../decisions/20261214-long-press.md#1-what-does-a-long-press-on-a-button-do), [record 2](../decisions/20261214-long-press.md#2-what-does-a-long-press-on-a-link-styled-as-a-button-do)). **A link or a picture** opens no browser menu either, anywhere in the app ([record 3](../decisions/20261214-long-press.md#3-which-links-lose-the-browsers-link-menu), [record 4](../decisions/20261214-long-press.md#4-what-does-a-long-press-on-a-picture-do)): no "Open in new tab" in the installed app. One rule in `app.css`, next to the focus rules, lists every control (`button`, the food rule block's `summary`, the tab and option roles, and the classes of links and labels that look like buttons) and sets `user-select: none`, `-webkit-tap-highlight-color: transparent`, `-webkit-touch-callout: none` and the custom property `--press-control`. CSS cannot stop the menu of Chrome and Firefox, so `app.js` calls `preventDefault()` on `contextmenu` when the target is, or is inside, an `a[href]` or an `img`, or when `--press-control` is set on it: the property inherits, so the text and icons inside a control count too (measured on an ASUS Zenfone 9: Chrome 158 and Firefox 162 both honour it for a link and for a picture). A new class on a link, label or clickable element in a `.razor` file goes into that rule, or into the list of text links and content labels in `tests/js/press-controls.test.mjs`; the test fails on a class in neither. Text elsewhere stays selectable, also a shopping list line (a `summary` that holds an ingredient), and so does the text of a link: only its menu goes. A text field keeps the menu (Paste). A recipe's address is copied with [Share → Copy](share-links.md). The focus rings are not touched.
- **`color-scheme`** is `dark` in the dark block and `light` in the light block, so the browser draws its own parts, such as radio buttons and scroll bars, to match.

When you change a colour, run `ThemeTests`, and put the new contrast in the table above.

## Files

- `src/RSipe.Client/wwwroot/css/app.css` (both palettes and the press rule), `src/RSipe.Client/wwwroot/css/print.css`
- `src/RSipe.Client/wwwroot/js/app.js`
- `src/RSipe.Client/wwwroot/index.html`
- `src/RSipe.Client/Pages/SettingsPage.razor`
- `src/RSipe.Client/Services/BrowserTheme.cs`
- `src/RSipe.Client/Resources/Strings.resx`, `src/RSipe.Client/Resources/Strings.nl.resx`
- `src/RSipe.Client/wwwroot/manifest.webmanifest`
- `src/RSipe.Client/wwwroot/icons/`, `tools/render-icons/`
- `tests/RSipe.App.Tests/AppIconTests.cs`, `tests/RSipe.App.Tests/ThemeTests.cs`, `tests/js/app-theme.test.mjs`, `tests/js/press-controls.test.mjs`
