# RSipe docs

RSipe is a small recipe app for family and friends, at [rsipe.com](https://rsipe.com): a Blazor WebAssembly PWA with an ASP.NET Core API, on .NET 10. What RSipe is meant to become (goal, stack, data model, priorities) is in [the product plan]({plan-link}) in Claude Docs.

These pages describe the code on `main`: what each feature does and how it works.

## What RSipe does today

RSipe has an install page at `/`, a health endpoint for the deploy, the app and the uptime check, the recipe API, and the app at `/app`. The app opens on the member's own recipes and the ones they pinned, with a "Find recipes" button to the recipes of other members. It shows a recipe scaled to another yield, with a timer on each step that has a duration, cooks it one step per screen in cooking mode, offers variations of a recipe such as a vegan version (the author's, and ones other members add), and has a three-page editor. The recipe API needs a signed-in member. Invited people sign in with a code from their mail, and the admin invites people; the login is on when `Login:Enabled` is set, as in Production; with it off, the app says that sign-in is coming. "About this version" shows the app's version, the API's version and the start time. The app has a dark and a light theme: it follows the device unless the user picks one on the Settings page, where they can also pick Dutch or English instead of following the browser. A recipe prints as a clean page, from the Print row of the recipe page's More menu, and "Save as PDF" names the file after the recipe. A member can set food rules (a diet, allergens and ingredients to avoid, and ingredients they don't like): recipes then warn, strike through what to leave out, and open a fitting variation on their own. Every recipe shows its diet and allergens as a row of icons with their words. A recipe can have a photo of the dish, and a product recipe one of the box. A member can share a published recipe: the Share row of the More menu makes a read-only link to a light page at `/r/{code}` that needs no account and shows a preview in chat apps. A member can put recipes on a shopping list, which adds up the ingredients, groups them by supermarket section and can be shared or copied as text.

## Pages

| Page | What it covers | Requirements |
|---|---|---|
| [Architecture](architecture.md) | The projects, what calls what, the paths and the request pipeline | R1 |
| [Fast start](fast-start.md) | The rules that keep a cached start fast for every feature, partial AOT, and how to measure a start | R6, R7 |
| [Migrations](migrations.md) | The rules every migration follows, the copy of the database before each migration, and how to put a copy back | The backup feature's R1 to R7 |
| [Landing page](features/landing-page.md) | `/`: the install page per platform in Dutch or English, and the pre-download of the app | R2, and the install page's R1 to R9 |
| [Health](features/health.md) | `GET /api/v1/health`, its answers and who uses it | R5 |
| [Security headers](features/security-headers.md) | The headers on every response, and the three content security policies | R11 |
| [App start](features/app-start.md) | The static shell, the service worker cache, the start time, "About this version" and the start-times page | R3, R6 |
| [Navigation](features/navigation.md) | The back button on every page (a recipe opened from the Find page goes back to it) with the title in the middle of its row, "RSipe" in the top bar as a link to the start screen, and "Loading…" in the middle of the page | The navigation feature's R1 to R7 |
| [Recipes](features/recipes.md) | The start screen's list of my recipes (own and pinned) and its Find recipes button, a recipe with scaling and sources, its More menu, the editor and its ingredient coverage check, the variations, the data, the API, the Development sign-in and the seed list | The recipes feature's R1 to R19, the ingredient coverage check's R1 to R10 (its bar and tap replaced by the missing-ingredients list's R1 to R11), and the variations' R1 to R17 |
| [Diet and allergen icons](features/diet-and-allergen-icons.md) | The row under the tiles with the recipe's diet (Vegan, Vegetarian, Pescatarian, Meat) and one chip per allergen, worked out from the ingredient labels, on the recipe page, cooking mode's ingredients screen, paper and the shared page, the "Not known yet" line, and the icons kept once in Lib | The diet and allergen icons' R1 to R12 |
| [Contributed variations](features/contributed-variations.md) | A member adds a variation to another member's recipe, the rights, the API, the check that hides one the author's edits broke, the code check, and the Account page list | The contributed variations' R1 to R14 |
| [Food rules](features/food-rules.md) | A member's diet, avoided allergens and ingredients and disliked ingredients, the warning block, the marks and strike-throughs on a recipe and in cooking mode, the fitting variation, the list mark and the "Fits my food rules" filter, and the privacy of the rules | The food rules feature's R1 to R17 |
| [Recipe import](features/import.md) | "Import" on the first page of a new recipe: a recipe from a link or from pasted text, the safe fetch, how a line, a US amount and a step are read, the summary and the checks in the editor, and the grams-per-cup column | The recipe import's R1 to R12, and the import changes' R1 to R7 |
| [Login](features/login.md) | Sign-in with a mailed code, sessions, limits, invites and the People page, leaving, the switch, the mail, and the go-live steps | The login feature's R1 to R18 |
| [Step timers](features/step-timers.md) | A timer on each step with a duration, several at once, the timers bar, the chime and vibration at the end, the screen kept on, and what happens when the app is in the background | The step timers feature's R1 to R11 |
| [Cooking mode](features/cooking-mode.md) | "Start": the ingredients to tick off, one large step per screen with its timer, swipe anywhere on the page with a hint that fades out, the page as high as the window, the overview, the screen kept on, and the place kept on the device | The cooking mode feature's R1 to R15, and the full-screen change's R1 to R5 |
| [Printing](features/printing.md) | The Print row of the More menu, the print layout with the ingredients beside the steps, the print palette, the PDF's file name, and the iPhone and iPad limit | The print layout's R1 to R11, and the print steps-beside change's R1 to R5 (its R1 and R2 replace the print layout's R12) |
| [Share links](features/share-links.md) | The Share row of the More menu and the panel, the read-only page at `/r/{code}` for people without an account, the chat preview, the limits, and how the code is kept out of logs | The share links feature's R1 to R14 |
| [Shopping list](features/shopping-list.md) | "Add to shopping list", the shopping list button, the shopping page with the summed lines by supermarket section, the staples, Share and Copy, and the list kept on the device | The shopping list feature's R1 to R13 |
| [Update banner](features/update-banner.md) | "New version, tap to update" after a deploy | R4 |
| [Retry banner](features/retry-banner.md) | "Can't reach RSipe, retrying…" while the API can't be reached | R10 |
| [Photos](features/photos.md) | A dish photo and a box photo per recipe: the editor fields, the resize in the browser, the upload and its checks, the files and the sweep, the photos on the recipe page, the list and the shared page | The dish photo feature's R1 to R15 |
| [Backups](features/backups.md) | The nightly copy of the database and the photos to the home server, the 30 days, the alert when copies stop, and how to put a copy back | The nightly backups' R1 to R9 |
| [Search and filters](features/search.md) | The search and filter buttons on the start screen's and the Find page's title line, the filters panel with its ready-in slider and type row, how a search is matched, the name matches on the device before the server answers and when it fails, the Find page (recipes of other members, its Cook filter, its own search and sort, Back from a recipe), the API parameters and the cooks list, and how fast it is | The search feature's R1 to R15 |
| [Pins and views](features/pins-and-views.md) | The sort button and its eight orders, the Pinned row (also with the pins of other members' recipes), the Pin row of a recipe page's More menu, how a view is counted, the two tables, the API, and the list copy on the device | The home page sorting and pin feature's R1 to R12 |
| [Languages](features/languages.md) | Dutch and English text and formats, and how each part picks its language | R2, R3, R7, and the settings page feature's R4 to R7 |
| [Theme](features/theme.md) | The dark and light palettes, their contrast, and how each device picks one | The install page's R10, and light mode's R1 to R10 |
| [Settings](features/settings.md) | The Settings page: a device's language (Same as device, Nederlands, English, with a restart) and theme, reached from the account page | The settings page feature's R1 to R11 |
| [Motion](features/motion.md) | Where the app moves (a new page, a cooking step, a panel, a dialog, a banner, the timers bar, "Loading…", a press), how it is kept cheap, and reduce motion | The motion feature's R1 to R15 |
| [Deployment](features/deployment.md) | The checks before a merge, the build and deploy on `main`, and the Cloudflare-only rule | R7 to R10 |
| [Logging](features/logging.md) | Traces, logs and metrics to OpenObserve, the app's error reports, the uptime check and the alerts | The logging feature's R1 to R15 |

R1 to R11 are the requirements of the walking skeleton, the first deploy. They, and those of later features, are in the project notes, outside this repo.

## How the pages are organised

- `architecture.md` describes the whole: the projects, the paths and the request pipeline.
- `fast-start.md` holds the rules every feature follows to keep the start fast, and how partial AOT works.
- `migrations.md` holds the rules every migration follows, and how to undo one on the server.
- `features/` has one page per feature.
- A class that needs explaining gets its own page in `classes/`. No class needs one yet.

## Conventions

- A PR that changes RSipe updates these pages in the same PR, so they always describe `main`.
- `CLAUDE.md` in the repo root gives Claude Code this rule, with the check to run before a PR.
- A page starts with what the feature does for the user, in one or two sentences. Then how it works, then the files involved as paths, such as `src/RSipe.Client/Services/ApiStatus.cs`.
- Diagrams are in Mermaid, which GitHub draws: `sequenceDiagram` for flows, `stateDiagram-v2` for states, `flowchart` for structure, and `block-beta` for wireframes.
- Plain English, short sentences. Describe the code as it is now, without its history.
- Facts come from the code: open the file before describing it.
- A new page goes in the table above.
