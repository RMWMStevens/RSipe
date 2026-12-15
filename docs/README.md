# RSipe docs

RSipe is a small recipe app for family and friends, at [rsipe.com](https://rsipe.com): a Blazor WebAssembly PWA with an ASP.NET Core API, on .NET 10. The goal, stack, data model and priorities are in [the product plan]({plan-link}) in Claude Docs.

These pages describe the code on `main`: what each feature does and how it works.

## What RSipe does today

RSipe has an install page at `/`, a health endpoint, the recipe API and the app at `/app`. The app lists the member's own, pinned and group recipes, with a Find page for the rest, shows one scaled to another yield with a timer on each step, and cooks it one step per screen in cooking mode. A recipe can have variations (the author's, and ones other members add), a photo, a read-only share link at `/r/{code}` and a clean print page. A three-page editor adds recipes, and an import reads a recipe from a link or pasted text. Invited people sign in with a mailed code. Recipes show diet and allergen icons. A member can set food rules, search and filter the list, pin and sort recipes, and keep a shopping list. The app has a dark and a light theme and Dutch and English text (Settings page).

## Pages

| Page | What it covers | Requirements |
|---|---|---|
| [Architecture](architecture.md) | The projects, what calls what, the paths and the request pipeline | R1 |
| [Fast start](fast-start.md) | The rules that keep a cached start fast, partial AOT, and how to measure a start | R6, R7 |
| [Migrations](migrations.md) | The rules every migration follows, the copy before each migration, and how to put it back | Backups R1 to R7 |
| [Landing page](features/landing-page.md) | `/`: the install page per platform in Dutch or English, and the pre-download of the app | R2, the install page's R1 to R9, Browser toolbars R6 |
| [Health](features/health.md) | `GET /api/v1/health`, its answers and who uses it | R5 |
| [Security headers](features/security-headers.md) | The headers on every response, and the three content security policies | R11 |
| [App start](features/app-start.md) | The static shell, the service worker cache, the start time, "About this version" and the start-times page | R3, R6 |
| [Navigation](features/navigation.md) | The back button and the title in the middle of the top row, and "RSipe" as a link to the start screen | Navigation R1 to R7 |
| [Recipes](features/recipes.md) | The start screen and its Find button, a recipe page with its sources and More menu, the start screen's fast start | Recipes R1 to R19 |
| [Recipe editor](features/recipe-editor.md) | The three-page editor, the ingredient coverage check and the missing-ingredients list | Coverage check R1 to R10 (its bar replaced by missing-ingredients R1 to R11) |
| [Recipe data](features/recipe-data.md) | Who sees and changes what, the tables, the Development sign-in and the seed list | Recipes R1 to R19 |
| [Recipe API](features/recipe-api.md) | The calls and their answers, and the rules of a save | Recipes R1 to R19 |
| [Scaling and amounts in steps](features/scaling.md) | The servings stepper and its rounding, batches for recipes in pieces, and the amount shown in a step | Recipes R1 to R19 |
| [Variations](features/variations.md) | The author's variations: code and icon, the picker, the editor, the rules and the data | Variations R1 to R17 |
| [Contributed variations](features/contributed-variations.md) | A member adds a variation to another's recipe: rights, API, the check, the Account list | Contributed variations R1 to R14 |
| [Diet and allergen icons](features/diet-and-allergen-icons.md) | The diet and allergen row under the tiles, worked out from the ingredient labels, and where it shows | Diet and allergen icons R1 to R12 |
| [Food rules](features/food-rules.md) | A member's diet and avoided allergens and ingredients, the warnings, the fitting variation, the list filter and privacy | Food rules R1 to R17 |
| [Recipe import](features/import.md) | "Import" on a new recipe: a link or pasted text, the safe fetch, the Import screen and its summary | Import R1 to R12, import changes R1 to R7 |
| [Recipe import: reading text](features/import-text.md) | How a line, a US amount and a step are read, the save limits, grams per cup | Import R1 to R12, import changes R1 to R7 |
| [Login](features/login.md) | Sign-in with a mailed code, sessions, limits, deny by default, the API, the switch, settings and go-live steps | Login R1 to R18 |
| [Accounts](features/accounts.md) | The sign-in form, the account page, the People page and invites, leaving, and the tables | Login R1 to R18 |
| [Groups](features/groups.md) | Pages, invitations, lists, food rules | Groups R1 to R16, group privacy R1 to R13 |
| [Login mail](features/mail.md) | The code mail and the invite mail, and the sender with its one retry | Login R1 to R18 |
| [Step timers](features/step-timers.md) | A timer on each step with a duration, several at once, the timers bar, the chime, the screen kept on, and the background | Step timers R1 to R11 |
| [Prep ahead](features/prep-ahead.md) | The "All steps" and "Prep ahead" tabs of a recipe, and how steps are picked | Prep-ahead view R1 to R11 |
| [Cooking mode](features/cooking-mode.md) | "Start": ingredients to tick off, one large step per screen, swipe, the overview and Back | Cooking mode R1 to R15, full-screen change R1 to R5, Browser toolbars R4 |
| [Cooking mode details](features/cooking-mode-details.md) | The timers, the screen kept on, variations, food rules, the place kept, and the fast start | Cooking mode R1 to R15 |
| [Printing](features/printing.md) | The Print row, the ingredients-beside-steps layout, the palette, the PDF's file name | The print layout's R1 to R11, and print steps-beside R1 to R5 (its R1 and R2 replace R12) |
| [Share links](features/share-links.md) | The Share row and panel, the read-only page at `/r/{code}` for people without an account, the chat preview, limits, the code kept out of logs | Share links R1 to R14 |
| [Shopping list](features/shopping-list.md) | "Add to shopping list", the shopping page with lines summed by section, staples, Share and Copy, the list on the device | Shopping list R1 to R13 |
| [App updates](features/app-updates.md) | A new version applies by itself, or by a tap | R4 |
| [Retry banner](features/retry-banner.md) | "Can't reach RSipe, retrying…" while the API can't be reached | R10 |
| [Install banner](features/install-banner.md) | The offer to install the app, on Android in a browser tab | Browser toolbars R5 |
| [Photos](features/photos.md) | A dish photo and a box photo per recipe: the editor fields, resize, upload, files, sweep, and where they show | Dish photo R1 to R15 |
| [Backups](features/backups.md) | The nightly copy of the database and photos to the home server, the stop alert, putting a copy back | Backups R1 to R9 |
| [Search and filters](features/search.md) | The search and filter buttons, the filters panel, how a search is matched, name matches on the device, API parameters | Search R1 to R15 |
| [Search speed](features/search-speed.md) | Timings and query plans | Search feature |
| [Find recipes](features/find.md) | The Find page: recipes outside the groups, its Cook filter and sort | My recipes and Find recipes R1 to R9 |
| [Offline recipes](features/offline-recipes.md) | Copies of the start screen's recipes and photos on the device, the sync, and reading offline | The offline recipes' R10 to R18 |
| [Pins and views](features/pins-and-views.md) | The sort button and its eight orders, the Pinned row, the Pin row, how a view is counted, tables and API | Sorting and pins R1 to R12 |
| [Languages](features/languages.md) | Dutch and English text and formats, and how each part picks its language | R2, R3, R7, and the settings page feature's R4 to R7 |
| [Translations](features/translations.md) | Machine translation between Dutch and English: what readers see, the sweep | The translations' R1 to R13 |
| [Theme](features/theme.md) | The dark and light palettes, their contrast, and how each device picks one | The install page's R10, light mode's R1 to R10, Browser toolbars R1 to R3 |
| [Settings](features/settings.md) | The Settings page: a device's language (with a restart) and theme | Settings page R1 to R11 |
| [Motion](features/motion.md) | Where the app moves, how it is kept cheap, and reduce motion | Motion R1 to R15 |
| [Loading](features/loading.md) | Grey shapes while content loads, what shows first, the recipe memory | Loading R1 to R11 |
| [Deployment](features/deployment.md) | The checks before a merge, the build and deploy on `main`, and the Cloudflare-only rule | R7 to R10 |
| [Logging](features/logging.md) | Traces, logs and metrics in OpenObserve, error reports, the uptime check and alerts | Logging R1 to R15 |

R1 to R11 are the requirements of the walking skeleton, the first deploy. They, and those of later features, are in the project notes, outside this repo.

## How the pages are organised

- `architecture.md`, `fast-start.md` and `migrations.md` describe the whole: the projects and paths, the fast-start rules and the migration rules.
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
