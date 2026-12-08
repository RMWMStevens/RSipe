# Theme

The app is dark: light text on a neutral dark background, with a blue accent for the title, links and the update banner. Every text pair has a contrast of at least 4.5:1, and every focus ring at least 3:1, as WCAG 2.2 AA asks. There is no light mode yet.

## The palette

All palette colours are CSS variables in one `:root` block at the top of `css/app.css`. Contrast is by the WCAG formula.

| Variable | Colour | Used for | Contrast |
|---|---|---|---|
| `--bg` | `#161616` | the page background, and the hole in the pan's handle | |
| `--panel` | `#232323` | the top bar | |
| `--border` | `#333333` | the line under the top bar | |
| `--text` | `#ececec` | text | 15.3:1 on `--bg` |
| `--muted` | `#a3a3a3` | "(from cache)" and "Preparing…" | 7.2:1 on `--bg` |
| `--accent` | `#5b9dff` | "RSipe" in the top bar, links, the update banner, the spiral in the start animation | 6.7:1 on `--bg`, 5.8:1 on `--panel` |
| `--accent-hover` | `#8ab8ff` | a link under the mouse | 9.0:1 on `--bg` |
| `--on-accent` | `#161616` | text and the focus ring on the update banner | 6.7:1 on `--accent` |
| `--focus` | `#ececec` | the focus ring | 15.3:1 on `--bg`, 9.2:1 on `--warning-bg` |
| `--warning`, `--warning-bg` | `#ffe8a3` on `#4a3b10` | the retry banner, and the error bar with its "Reload" link | 9.0:1 |
| `--pan`, `--pan-inside` | `#3d3d3d`, `#292929` | the pan in the start animation | shapes only |
| `--shadow` | `rgba(0, 0, 0, 0.5)` | the shadow above the error bar | shapes only |
| `--edge` | `#8a8a8a` | the edges of fields, round buttons, type buttons and the source badge | 5.2:1 on `--bg`, 4.6:1 on `--panel`, 4.9:1 on `--field` |
| `--field` | `#1c1c1c` | fields inside a card, the open ingredient form | `--text` 14.4:1, `--muted` 6.8:1, `--accent` 6.3:1 on it |
| `--selected` | `#1d2a40` | a picked type button, the active suggestion | `--text` 12.2:1 on it; its `--accent` edge 5.3:1 |
| `--draft` | `#e8c37a` | the "Draft" badge, and the "Waiting" badge on the People page, text and edge | 9.4:1 on `--panel`, 10.8:1 on `--bg` |
| `--danger`, `--on-danger` | `#ff8f80`, `#161616` | field errors (with an icon), "Delete" | 8.2:1 on `--bg`, 7.1:1 on `--panel`; `--on-danger` 8.2:1 on `--danger` |

On cards (`--panel`) text is 13.3:1, muted text 6.2:1 and the accent 5.8:1; the suggestion list (`--border`) holds text at 10.7:1 and "+ New ingredient" in `--accent-hover` at 6.3:1. A picked type button also shows a check mark and bold text, and the "Draft" badge is text, so no meaning rests on colour alone.

With "reduce motion", "Preparing…" pulses in `--text` down to 0.55 opacity: at its faintest that is `#8c8c8c`, 5.4:1 on `--bg`.

## How it works

```mermaid
flowchart LR
    root[":root in css/app.css"] --> rules["CSS rules: var(--…)"]
    root --> svg["Start animation: classes start-pan, start-pan-inside, start-hole, start-spiral"]
    fixed["Fixed values: theme-color in index.html, theme_color and background_color in manifest.webmanifest"]
```

- **CSS rules** use `var(--…)`, never a colour of their own. A new rule does the same, so light mode can later be one more block that sets the same variables.
- **The start animation** in `index.html` is SVG. It takes its palette colours from classes, because an SVG attribute can't read a CSS variable and the content security policy allows no `style` attributes. The sauce, the herbs, the spoon, the hand and the sleeve keep their own colours in the SVG.
- **Fixed values:** the browser reads three colours outside CSS, so they repeat the palette. `theme-color` in `index.html` and `theme_color` in the manifest are `#232323`, the top bar, so the phone's status bar matches it. `background_color` in the manifest is `#161616`: Android shows it on the splash screen while the installed app opens. When you change `--panel` or `--bg`, change these too.
- **The focus ring** is 3 px in `--focus`, 3 px outside a link or a button, 2 px outside a field. On the update banner it sits 6 px inside, in `--on-accent`: the banner spans the full width, so a ring outside it would run off the window.
- **The placeholder icons** in `icons/` are "RS" in `#161616` on `#5b9dff`: `rsipe-192.png`, `rsipe-512.png` and `rsipe-maskable-512.png`. The manifest, the app's `index.html` and both pages of `/` link them. Chrome on Android doesn't download an icon again while its URL stays the same, so a new icon needs new file names; an installed app then offers it under **⋮ → Review app update** ([Chrome](https://developer.chrome.com/blog/improvements-to-web-app-updates)).
- **The page at `/`** uses the same palette, with fixed values in its own stylesheet, `src/RSipe.App/wwwroot/css/landing.css`. Change both together. See [Landing page](landing-page.md#colours-and-accessibility).

When you change a colour, compute the contrast of each pair in the table again.

## Files

- `src/RSipe.Client/wwwroot/css/app.css`
- `src/RSipe.Client/wwwroot/index.html`
- `src/RSipe.Client/wwwroot/manifest.webmanifest`
- `src/RSipe.Client/wwwroot/icons/`
