# RSipe docs

RSipe is a small recipe app for family and friends, at [rsipe.com](https://rsipe.com): a Blazor WebAssembly PWA with an ASP.NET Core API, on .NET 10. Goal, stack and data model: [the product plan]({plan-link}) in Claude Docs.

## What RSipe does today

RSipe has an install page at `/`, the recipe API and the app at `/app`. The app lists the member's own, pinned, added and group recipes, with a Find page for the rest. A recipe scales, has step timers and cooks one step per screen, and can have variations, a photo, a share link at `/r/{code}` and a print page. A three-page editor and an import add recipes. Invited people sign in by mail. Recipes show diet and allergen icons. A member can set food rules, search, filter, pin and sort recipes, keep a shopping list and a week plan with reminders, and scan a box's barcode for its cooking time. It has a dark and a light theme, in Dutch and English.

## Pages

| Page | What it covers | Requirements |
|---|---|---|
| [Architecture](architecture.md), [.NET SDK](dotnet-sdk.md) | The projects, calls, paths, pipeline; the pinned SDK | R1 |
| [Fast start](fast-start.md) | Rules that keep a cached start fast, partial AOT, measuring a start | R6, R7 |
| [Migrations](migrations.md) | The rules every migration follows, the copy before each migration, and how to put it back | Backups R1 to R7 |
| [Landing page](features/landing-page.md) | `/`: the install page per platform, in Dutch or English, and the app's pre-download | R2, the install page's R1 to R9, Browser toolbars R6 |
| [Health](features/health.md) | `GET /api/v1/health`, its answers and who uses it | R5 |
| [Security headers](features/security-headers.md) | The headers on every response, and the three content security policies | R11 |
| [App start](features/app-start.md) | The static shell, the service worker cache, the start time, "About this version" and the start-times page | R3, R6 |
| [Navigation](features/navigation.md) | The back button and the title in the middle of the top row, and "RSipe" as a link to the start screen | Navigation R1 to R7 |
| [Recipes](features/recipes.md), [recipe page](features/recipe-page.md) | The start screen and fast start; a recipe's page with its plus and More menus | Recipes R1 to R19 |
| [Recipe editor](features/recipe-editor.md) | The three-page editor, the coverage check and the missing-ingredients list | Coverage check R1 to R10 (its bar replaced by missing-ingredients R1 to R11) |
| [Recipe data](features/recipe-data.md) | Who sees and changes what, the tables, Development sign-in, seed list | Recipes R1 to R19 |
| [Recipe API](features/recipe-api.md) | The calls and their answers, and the rules of a save | Recipes R1 to R19 |
| [Scaling and amounts in steps](features/scaling.md) | The servings stepper and its rounding, batches for recipes in pieces, and the amount shown in a step | Recipes R1 to R19 |
| [Variations](features/variations.md) | The author's variations: code, icon, picker, editor, rules, data | Variations R1 to R17 |
| [Contributed variations](features/contributed-variations.md) | A member adds a variation to another's recipe: rights, API, check | Contributed variations R1 to R14 |
| [Diet and allergen icons](features/diet-and-allergen-icons.md) | The diet and allergen row under the tiles, from the labels | Diet and allergen icons R1 to R12 |
| [Swaps](features/swaps.md), [admin ingredients](features/admin-ingredients.md) | Catalogue swaps, admin page, Make it, Fits with swaps; the admin's ingredient page | Swaps R1 to R16, Admin ingredients R1 to R15 |
| [Food rules](features/food-rules.md) | A member's diet and avoided allergens and ingredients, warnings, fitting variation, list filter, privacy | Food rules R1 to R17 |
| [Recipe import](features/import.md) | "Import" on a new recipe: a link or text, the safe fetch, the screen and its summary | Import R1 to R12, import changes R1 to R7 |
| [Recipe import: reading text](features/import-text.md) | How a line, a US amount and a step are read, the save limits, grams per cup | Import R1 to R12, import changes R1 to R7 |
| [Login](features/login.md) | Mailed-code sign-in, sessions, limits, the API, the switch, settings, go-live | Login R1 to R18 |
| [Accounts](features/accounts.md) | The sign-in form, the account page, the People page and invites, leaving, and the tables | Login R1 to R18 |
| [Groups](features/groups.md), [food rules](features/group-food-rules.md) | Pages, invitations, lists, food rules | Groups R1 to R16, group privacy R1 to R13 |
| [Who's eating](features/whos-eating.md) | The pick the checks follow, and "Suggested" | Who's eating R1 to R10 |
| [Login mail](features/mail.md) | The code mail and the invite mail, and the sender with its one retry | Login R1 to R18 |
| [Step timers](features/step-timers.md) | Several step timers at once, the bar, the chime, screen kept on, background | Step timers R1 to R11 |
| [Prep ahead](features/prep-ahead.md) | The "All steps" and "Prep ahead" tabs, and how steps are picked | Prep-ahead view R1 to R11 |
| [Cooking mode](features/cooking-mode.md) | "Start": ingredients to tick off, a step per screen, swipe, overview, Back | Cooking mode R1 to R15, full-screen change R1 to R5, Browser toolbars R4 |
| [Cooking mode details](features/cooking-mode-details.md) | Timers, screen on, variations, food rules, place kept, fast start | Cooking mode R1 to R15 |
| [Wide layout](features/wide-layout.md) | A tablet or browser window: ingredients beside the steps, a card grid, the admin pages in two columns | Browser and tablet view R1 to R12, Wide admin pages R1 to R12 |
| [Printing](features/printing.md) | The Print row, the steps-beside layout, the palette, the PDF's file name | The print layout's R1 to R11, and print steps-beside R1 to R5 (its R1 and R2 replace R12) |
| [Share links](features/share-links.md) | The Share panel, the read-only page at `/r/{code}`, chat preview, limits, logs | Share links R1 to R14 |
| [Shopping list](features/shopping-list.md) | Lines by section with whole packs, staples, Share and Copy | Shopping list R1 to R13, pack sizes R1 to R10 |
| [Week plan](features/week-plan.md), [reminders](features/freezer-reminders.md) | Meals, freezing, trips, push | Week plan R1 to R14, freshness R1 to R4 |
| [App updates](features/app-updates.md) | A new version applies by itself, or by a tap | R4 |
| [Retry banner](features/retry-banner.md) | "Can't reach RSipe, retrying…" while the API can't be reached | R10 |
| [Install banner](features/install-banner.md) | The offer to install the app on Android | Browser toolbars R5 |
| [Photos](features/photos.md) | Dish and box photos: editor, resize, upload, files, sweep, display | Dish photo R1 to R15 |
| [Barcode scan](features/barcode-scan.md) | Scan a box: product page, shared cooking time and timer, box photo | Barcode scan R1 to R20 |
| [Backups](features/backups.md) | Nightly off-server copy, alert, restore | Backups R1 to R9 |
| [Search and filters](features/search.md), [on the device](features/search-on-device.md) | Filters, matching, API parameters, device matches | Search R1 to R15 |
| [Search speed](features/search-speed.md) | Timings and query plans | Search feature |
| [Find recipes](features/find.md) | The Find page: recipes outside the groups, its Cook filter and sort | My recipes and Find recipes R1 to R9 |
| [Offline recipes](features/offline-recipes.md) | Copies of recipes and photos on the device, sync, reading offline | The offline recipes' R10 to R18 |
| [Pins and views](features/pins-and-views.md), [added](features/added-recipes.md) | Sort orders, pins, views; Add to my recipes | Sorting and pins R1 to R12 |
| [Languages](features/languages.md) | Dutch and English text and formats, and how each part picks one | R2, R3, R7, and the settings page's R4 to R7 |
| [Translations](features/translations.md) | Machine translation between Dutch and English: what readers see, the sweep | The translations' R1 to R13 |
| [Theme](features/theme.md), [focus and long press](features/focus-and-long-press.md) | Palettes, contrast, how a device picks one; focus rings, long press | The install page's R10, light mode's R1 to R10, Browser toolbars R1 to R3 |
| [Settings](features/settings.md) | The Settings page: a device's language, theme and reminder | Settings page R1 to R11 |
| [Motion](features/motion.md) | Where the app moves, how it stays cheap, reduce motion | Motion R1 to R15 |
| [Loading](features/loading.md) | Grey shapes while content loads, what shows first, recipe memory | Loading R1 to R11 |
| [Deployment](features/deployment.md) | The checks before a merge, the build and deploy on `main`, and the Cloudflare-only rule | R7 to R10 |
| [Logging](features/logging.md), [client errors](features/client-errors.md) | Traces, logs and metrics in OpenObserve, uptime check, alerts; app error reports | Logging R1 to R15 |

Bare R numbers are the first deploy's; all requirements are in the project notes outside this repo.

## How the pages are organised

- `architecture.md`, `dotnet-sdk.md`, `fast-start.md` and `migrations.md` describe the whole.
- `features/` has one page per feature.
- `decisions/` has one page per topic with Roel's decision records. Its index is `decisions/README.md`.

## Conventions

- A PR that changes RSipe updates these pages in the same PR, so they always describe `main`.
- A page starts with what the feature does for the user, in one or two sentences. Then how it works, then the files involved as paths, such as `src/RSipe.Client/Services/ApiStatus.cs`.
- Diagrams are in Mermaid, which GitHub draws: `sequenceDiagram` for flows, `stateDiagram-v2` for states, `flowchart` for structure, and `block-beta` for wireframes.
- Plain English, short sentences. Describe the code as it is now, without its history.
- Facts come from the code: open the file before describing it.
- A new page goes in the table above.
- A page over 20,000 bytes is split by topic, and new text aims at 15,000 (`CLAUDE.md`).
