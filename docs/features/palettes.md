# Looks, palettes and sizes

The app has two looks, **Calm** (the default) and **Ink and yellow**, each in a dark and a light palette with a choice of accent colours: 16 palettes. Calm is soft cards on a quiet page with a blue accent. Ink and yellow is the logo's two colours, lines instead of cards and tighter corners. Each device picks on the [Settings page](settings.md); how a pick is applied is in [Theme](theme.md#choosing-the-theme).

Every text pair has a contrast of at least 4.5:1, and every focus ring, field edge and filled control at least 3:1, as WCAG 2.2 AA asks. Over all 16 palettes, of the pairs `ThemeTests` checks, the lowest text pair is 4.64:1 (`--danger` on `--border`, light Ink), the lowest variation icon 4.57:1 (`--code-green` on `--selected`, light Ink with plum) and the lowest non-text pair 3.02:1 (`--fill` on `--panel`, dark Calm with plum), computed 22 Dec 2026.

In dark Calm `--fill` is under 3:1 on `--soft` (2.43 to 2.74) and on `--selected` (2.15 to 2.64), so no control or state is drawn with it there. A count badge can sit there: its number on `--fill` has at least 4.5:1.

## Colours

All palette colours are CSS variables at the top of `css/app.css`. `data-look`, `data-theme` and `data-accent` on `<html>` pick the blocks.

| Variable | Calm dark | Calm light | Ink dark | Ink light | Used for |
|---|---|---|---|---|---|
| `--bg` | `#101216` | `#f2f4f7` | `#131313` | `#f9f9f7` | the page and the top bar |
| `--panel` | `#1b1e24` | `#fcfdfe` | `#131313` | `#f9f9f7` | cards, menus, the timers bar |
| `--field` | `#15181d` | `#fcfdfe` | `#1b1b1b` | `#fdfdfc` | fields, the pill of a switch with two or three parts |
| `--border` | `#2b3038` | `#e0e4ea` | `#333331` | `#d9d9d4` | dividing lines, loading shapes |
| `--edge` | `#7f8794` | `#78808c` | `#85857f` | `#7b7b76` | edges of fields, tick boxes, radio buttons and switches |
| `--text` | `#eceef2` | `#15181d` | `#f0f0ec` | `#161616` | text |
| `--muted` | `#a4abb7` | `#545b66` | `#a9a9a3` | `#595955` | notes, hints, a card's details |
| `--focus` | `#eceef2` | `#15181d` | `#f0f0ec` | `#161616` | the focus ring |
| `--soft`, `--on-soft` | `#2a2f38`, `#eceef2` | `#e3e8ef`, `#15181d` | `#272725`, `#f0f0ec` | `#ebebe7`, `#161616` | buttons and chips that are not the main one |
| `--accent` | `#8ab6ff` | `#1b5cc8` | `#f5c518` | `#161616` | links, text and icons that stand out, the edge of what is picked, ticked boxes, radio buttons and switches |
| `--accent-hover` | `#b0ceff` | `#154a9e` | `#ffdc5e` | `#444444` | a link under the mouse |
| `--brand` | `#5b9dff` | `#1b5cc8` | `#5b9dff` | `#1b5cc8` | the name "RSipe" next to the logo: the same blue in both looks and with every accent |
| `--fill`, `--on-accent` | `#2f6bde`, `#ffffff` | `#1b5cc8`, `#ffffff` | `#f5c518`, `#161616` | `#161616`, `#fdfdfc` | the background of a filled button, badge or banner, and its text |
| `--selected` | `#1f3153` | `#dde8fb` | `#453a10` | `#fbe08a` | the background of what is picked |
| `--lift` | none | two soft shadows | none | none | a card's shadow |
| `--card-line` | transparent | transparent | `#333331` | `#d9d9d4` | a card's edge |
| `--over` | `rgba(27, 30, 36, 0.92)` | `rgba(252, 253, 254, 0.94)` | `rgba(27, 27, 27, 0.94)` | `rgba(253, 253, 252, 0.95)` | a button on a photo |

These are the same in both looks, dark / light: warnings `--warning` on `--warning-bg` (`#ffe3a0` on `#3a2f12` / `#4a3500` on `#fdf0cc`); `--danger` (`#ff9a8c` / `#b42318`), `--danger-soft` (`#3d211f` / `#fbe6e3`) and `--on-danger`; `--draft` for the "Check this line" mark and hint (the "Draft" badge is `--warning` on `--warning-bg`); `--swap` for a name a variation swapped into a step; `--success` and `--on-success` for the [Save button](save-button.md); the four `--code-*` icon colours of a variation's code (light Ink has a darker orange); the start animation's `--pan`, `--pan-inside`, `--hand-line` and `--spiral`; `--shadow`, `--backdrop` and `--pulse-faintest`.

- The spiral is set once, in the dark block: golden yellow on the sauce (`#9a4423`) in every palette, so the pan still looks like food. At opacity 0.9 it is 3.5:1 on the sauce.
- With "reduce motion", the start caption fades down to `--pulse-faintest` of `--text`, which stays at least 4.5:1.
- No meaning rests on colour alone: a picked chip also has a tick, the "Draft" badge is a word, a variation icon has its own shape.
- In Ink and yellow the notices are blue with white text in both themes, not the look's own fill: the update banner (with its "updating" and "updated" bars), the install banner and the import notice. The override in `css/app.css` sets `--fill` (`#2f6bde` dark, `#1b5cc8` light) and `--on-accent` (`#ffffff`) on the notice itself, so its text, focus rings and buttons follow. It sits in `@media screen`: a variable set on the element itself would also beat the print palette. The contrast is 4.91:1 dark and 6.16:1 light. Calm keeps the palette's fill. `NoticeStyleTests` checks the values and their contrast.

## Accent colours

| Look | Offered, the look's own first | What the accent colours |
|---|---|---|
| Calm | Blue, Green, Plum, Graphite | `--accent`, `--accent-hover`, `--fill`, `--selected` |
| Ink and yellow | Yellow, Blue, Green, Plum | dark: the same four, so the main buttons too; light: only `--selected`, what is picked. Black stays |

A kept accent that the look does not offer (Graphite in Ink, Yellow in Calm) shows the look's own colour and stays kept.

## Sizes

The sizes are variables in a second `:root` block of `css/app.css`.

| Set | Values |
|---|---|
| Text | `--text-xs` 13 px, `--text-s` 15 px, the page's own 16 px (`1rem`), `--text-m` 17 px, `--text-l` 20 px, `--text-xl` 26 px, `--text-2xl` 28 px (cooking mode, the Ink title) |
| Corners | `--radius-s` 8, `--radius-m` 12, `--radius-l` 16 px, `--radius-pill`; in Ink 4, 6, 8, 8 |
| Gaps | steps of 4 px (2 px between the parts of one item) |
| Icon lines | `--icon-line` 2 |

**Text size** on the Settings page is Normal, Large (112.5%) or Larger (125%): `data-text` on `<html>` sets the root font size, so text and the `rem` sizes grow together.

`tests/RSipe.App.Tests/SizeCssTests.cs` fails on a corner, a text size or a gap outside these sets.

## Rules for new CSS

- Use `var(--…)`, never a colour of your own. Two are the same everywhere: the thin shadow round a language flag and the black behind the camera view. The other exceptions set their own values: the accent samples of the Settings page (`.swatch-*` in `css/menus-and-settings.css`), where the page holds only the picked accent's variables, and the notices in Ink and yellow, which set `--fill` and `--on-accent` on themselves (see above). `ThemeTests` compares each sample with its palette. In a Windows contrast theme (forced colours) the samples keep their colours.
- A filled button, badge or banner takes `--fill` with `--on-accent`, never `--accent` as its background. A ticked box, a radio button and a switch take `--accent`, with `--panel` for the mark.
- A new variable gets a value in both `:root` theme blocks, and in the print palette of `css/print.css`. An Ink block overrides only what differs.
- No palette selector is more specific than `:root[data-theme]`, so the print palette wins on paper.
- When you change a colour, run `ThemeTests`, which checks every pair in all 16 palettes, and update the table above.

## Files

- `src/RSipe.Client/wwwroot/css/app.css`
- `src/RSipe.Client/wwwroot/css/menus-and-settings.css` (the accent samples), `src/RSipe.Client/wwwroot/css/print.css`
- `tests/RSipe.App.Tests/ThemeTests.cs`, `tests/RSipe.App.Tests/SizeCssTests.cs`, `tests/RSipe.App.Tests/NoticeStyleTests.cs`
