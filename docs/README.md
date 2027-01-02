# RSipe docs

RSipe is a recipe app for family and friends at [rsipe.com](https://rsipe.com): a Blazor WebAssembly PWA with an ASP.NET Core API on .NET 10.

## What RSipe does today

RSipe has a landing page at `/`, the recipe API and the app at `/app`. The app lists the member's own, pinned, added and group recipes; Find has the rest. A recipe scales, has step timers and cooks one step per screen, and can have variations, a photo, a share link at `/r/{code}` and a print page. A three-page editor and an import (link, text, photo) add recipes. A member can set food rules, search, filter, pin and sort recipes, keep a shopping list and a week plan with reminders, and scan a box's barcode for its cooking time. Dark and light themes, Dutch and English.

## Pages

| Page | What it covers | Requirements |
|---|---|---|
| [Architecture](architecture.md), [settings](settings.md), [.NET SDK](dotnet-sdk.md) | The projects, calls, paths, pipeline; every setting; the pinned SDK | R1 |
| [Fast start](fast-start.md) | Rules for a fast cached start, partial AOT, measuring a start | R6, R7 |
| [Migrations](migrations.md) | The rules, the copy before each migration, how to put it back, each migration so far | Backups R1 to R7 |
| [Landing page](features/landing-page.md) | `/`: install steps, reasons, pictures, Dutch or English, pre-download | R2, install page R1 to R9, landing page R1 to R11, Browser toolbars R6 |
| [Health](features/health.md) | `GET /api/v1/health`, its answers and who uses it | R5 |
| [Security headers](features/security-headers.md) | The headers on every response, the three content security policies | R11 |
| [App start](features/app-start.md), [service worker](features/service-worker.md) | The static shell, service worker cache, start time, "About this version", start-times page | R3, R6 |
| [Navigation](features/navigation.md), [main bar](features/main-navigation.md), [history](features/history-after-a-save.md) | Back button, title, "RSipe"; bottom or top bar; history | Navigation R1 to R7 |
| [Back and quitting](features/back-and-quitting.md) | Where Back goes from each page, and the question before the installed app closes | Back and quitting R1 to R13 |
| [Recipes](features/recipes.md), [recipe page](features/recipe-page.md) | The start screen and fast start, the daily limits per member; a recipe's page with plus and More menus | Recipes R1 to R19 |
| [Recipe editor](features/recipe-editor.md), [coverage](features/ingredient-coverage.md) | The three-page editor, missing ingredients | Coverage check R1 to R10, missing ingredients R1 to R11 |
| [Recipe data](features/recipe-data.md) | Who sees and changes what, the tables, dev sign-in, seed list | Recipes R1 to R19 |
| [Recipe API](features/recipe-api.md) | The calls and their answers, the rules of a save | Recipes R1 to R19 |
| [Scaling and amounts in steps](features/scaling.md) | The servings stepper, rounding, batches for pieces, amounts in steps | Recipes R1 to R19 |
| [Variations](features/variations.md) | The author's variations: code, icon, picker, editor, rules, data | Variations R1 to R17 |
| [Contributed variations](features/contributed-variations.md) | A member adds a variation to another's recipe: rights, API, check | Contributed variations R1 to R14 |
| [Copy a recipe](features/copy-a-recipe.md) | "Make my own version" of another's recipe, and its "Based on" line | Copy a recipe R1 to R15 |
| [Recipe history](features/recipe-history.md) | Older versions of a recipe: read one and put it back | Recipe version history R1 to R20 |
| [Personal notes](features/personal-notes.md) | A note on a recipe, for the writer or their groups: page, cooking mode, paper, offline | Personal notes R1 to R20 |
| [Ratings](features/ratings.md) | Four rows of stars per member and recipe, the average on the page and the cards, "Best rated" | Ratings R1 to R9 |
| [Cooked meals](features/cooked-meals.md) | The Cooked button and its sheet, the week plan's tick, the Remember-what-I-ate switch, the last day eaten in "Suggested", taking what was used off At home | Cooked button R10 to R20, At home R19, R20 |
| [Diet and allergen icons](features/diet-and-allergen-icons.md) | The diet and allergen row under the tiles | Diet and allergen icons R1 to R12 |
| [Swaps](features/swaps.md), [admin ingredients](features/admin-ingredients.md) | Catalogue swaps, Make it, Fits with swaps; admin ingredient page | Swaps R1 to R16, Admin ingredients R1 to R15 |
| [Nutrition](features/nutrition.md) | One portion's nutrition, under the label row | Nutrition R1 to R12 |
| [Food rules](features/food-rules.md), [details](features/food-rules-details.md) | Diet, avoids, warnings, fitting variation, filter, privacy | Food rules R1 to R17 |
| [Guest rules](features/guest-rules.md) | The list's filters as rules for guests: on the recipe, a week plan meal and the shopping list | More tags and filters R12, R14 to R17 |
| [Highest spice level](features/highest-spice-level.md) | A spice limit in the food rules: the warning, the cards, the filter | Highest spice level R1 to R13 |
| [Recipe import](features/import.md), [text](features/import-text.md), [photo](features/photo-import.md), [jobs](features/import-jobs.md), [reader](features/photo-import-reader.md) | "Import" on a new recipe: link, text or 1 to 3 photos; the safe fetch; the AI reader | Import R1 to R19, import changes R1 to R7 |
| [Login](features/login.md) | Mailed-code sign-in, sessions, limits, the API, the switch, settings, go-live | Login R1 to R18 |
| [Accounts](features/accounts.md) | The sign-in form, account page, People page and invites, leaving, the tables | Login R1 to R18 |
| [Groups](features/groups.md), [food rules](features/group-food-rules.md), [notices](features/group-invitation-notices.md) | Pages, lists, rules | Groups R1 to R16, group privacy R1 to R13, group invitations R1 to R13 |
| [Who's eating](features/whos-eating.md) | The pick the checks follow, and "Suggested" | Who's eating R1 to R10 |
| [Join requests](features/join-requests.md) | The form on the landing page, the admin's answer, the push and the list mail | Join requests R1 to R26 |
| [Login mail](features/mail.md) | The code and invite mails, the sender trying the addresses in turn and one retry | Login R1 to R18 |
| [Step timers](features/step-timers.md) | Timers, the bar, chime, screen on, background | Step timers R1 to R11 |
| [Prep ahead](features/prep-ahead.md) | The "All steps" and "Prep ahead" tabs, and how steps are picked | Prep-ahead view R1 to R11 |
| [Cooking mode](features/cooking-mode.md), [gestures](features/cooking-mode-gestures.md) | "Start": ingredients to tick off, a step per screen, swipe, Back | Cooking mode R1 to R15, full-screen change R1 to R5, Browser toolbars R4 |
| [Cooking mode details](features/cooking-mode-details.md) | Timers, screen on, variations, food rules, place kept, fast start | Cooking mode R1 to R15 |
| [Wide layout](features/wide-layout.md) | Tablet or browser: recipe rows and sidebars, direct actions, steps beside ingredients, admin, top bar, banners and the other wide pages | Browser and tablet view R1 to R12; wide Home and buttons R1 to R15 |
| [Printing](features/printing.md) | Print row, steps-beside layout, palette, PDF name | The print layout's R1 to R11, and print steps-beside R1 to R5 (its R1 and R2 replace R12) |
| [Short messages](features/short-messages.md) | What says that something worked, at the bottom of the window, with Open or Undo | Pop-up sheets, week plan day cards and short messages R1 to R6 |
| [Short texts and the info button](features/info-button.md) | No text over 80 characters; a longer explanation behind an (i) or in a closed accordion | Short texts with an info button R1 to R10 |
| [Sheets](features/sheets.md) | The sheet that forms, filters, sort and who's eating open in: how it closes, focus, keyboard, offline | Pop-up sheets R7 to R12 |
| [Share links](features/share-links.md) | The Share panel, read-only page at `/r/{code}`, chat preview, limits, logs | Share links R1 to R14 |
| [Shopping list](features/shopping-list.md), [amounts](features/shopping-list-amounts.md) | Lines by section, whole packs, staples, Share, Copy | Shopping list R1 to R13, pack sizes R1 to R10 |
| [At home](features/at-home.md) | The list of what you have at home, the week card, the shopping list that leaves it out, the recipes that use it, freezer ticks on a new meal, the days an item is planned on | At home R1 to R18, R24, R25 |
| [Week plan](features/week-plan.md), [reminders](features/freezer-reminders.md) | Day cards, meals, freezing, freshness, trips, push | Week plan R1 to R14, freshness R1 to R9, pop-up sheets R13 to R17 |
| [Ready items and notes](features/day-entries.md) | A frozen pizza or a note on a day of the week plan, "Eaten" | At home R26 to R32 |
| [App updates](features/app-updates.md) | A new version applies by itself, or by a tap | R4 |
| [Connection state](features/connection.md) | "Not connected" on each drop, then a top-bar icon; server actions off | R10 |
| [Install banner](features/install-banner.md) | The offer to install the app on Android | Browser toolbars R5 |
| [Photos](features/photos.md), [on the server](features/photos-server.md) | Dish and box photos: editor, resize, upload, files, sweep, display | Dish photo R1 to R15 |
| [Barcode scan](features/barcode-scan.md) | Scan a product: product page, shared cooking time and timer, box photo | Barcode scan R1 to R20 |
| [Backups](features/backups.md) | Nightly off-server copy, alert, restore | Backups R1 to R9 |
| [Search and filters](features/search.md), [matching and API](features/search-api.md), [on the device](features/search-on-device.md), [more filters](features/more-filters.md), [diet and allergens](features/diet-and-allergen-filters.md), [seasons](features/seasons.md) | Filters, matching, API parameters, device matches, the style and spice filters, typo tolerance, the diet and allergen filters | Search R1 to R15, Seasons R1 to R14 |
| [Search speed](features/search-speed.md) | Timings, query plans | Search |
| [Statistics](features/statistics.md) | What was saved with offers per month, meals cooked per week or month, the most cooked and best rated recipes | Cooking statistics R1 to R18 |
| [Find recipes](features/find.md) | The Find page: recipes outside the groups, Cook filter and sort | My recipes and Find recipes R1 to R9 |
| [Offers](features/offers.md) | The offers page: the store pick, cards with the euros off, a recipe's offer block, the week plan's line, the shopping list's store names | Supermarket offers R1 to R22 |
| [Offline recipes](features/offline-recipes.md), [drafts](features/offline-drafts.md) | Device copies, offline reading and writing | Offline recipes R10 to R18, offline use R4 to R12 |
| [Pins and views](features/pins-and-views.md), [sorting](features/sorting.md), [added](features/added-recipes.md) | Sort orders, pins, views; Add to my recipes | Sorting and pins R1 to R12 |
| [Languages](features/languages.md) | Dutch and English text and formats, how each part picks one | R2, R3, R7, and the settings page's R4 to R7 |
| [Translations](features/translations.md), [details](features/translations-details.md), [corrections](features/translation-corrections.md) | Machine translation, Dutch and English; a member's corrections | Translations R1 to R13, corrections R14 to R30 |
| [Theme](features/theme.md), [looks and palettes](features/palettes.md), [focus and long press](features/focus-and-long-press.md), [Save button](features/save-button.md) | Looks, theme pick; focus, long press; Saved state | The install page's R10, light mode's R1 to R10, Browser toolbars R1 to R3 |
| [Settings](features/settings.md) | Language, theme, look, accent, text size, navigation, reminder | Settings page R1 to R11 |
| [Motion](features/motion.md) | Where the app moves, how it stays cheap, reduce motion | Motion R1 to R15 |
| [Loading](features/loading.md) | Grey shapes while loading, what shows first, recipe memory | Loading R1 to R11 |
| [Deployment](features/deployment.md), [only Cloudflare](features/only-cloudflare.md) | Checks before a merge, build and deploy on `main` | R7 to R10 |
| [Wiki](features/wiki.md) | The GitHub wiki generated from `README.md` and `docs/`, on each push to `main` that changes them | the note's R1 to R7 |
| [Download size](features/download-size.md) | The budget of `/app`'s first download, what the publish strips | R7 |
| [Licence notices](features/licence-notices.md) | Third-party notices, source credits | R1 to R3 |
| [Start-time check](features/start-time-check.md) | On demand: a PR's cached start against its base's | R6 |
| [Logging](features/logging.md), [client errors](features/client-errors.md) | Traces, logs, metrics in OpenObserve, uptime check, alerts; app error reports | Logging R1 to R15 |

Bare R numbers are the first deploy's; their notes are outside this repo.

## How the pages are organised

- `architecture.md`, `dotnet-sdk.md`, `fast-start.md` and `migrations.md` describe the whole.
- `features/` has one page per feature.
- `decisions/`: one page per topic with Roel's decision records, indexed in `decisions/README.md`.

## Conventions

- A page starts with what the feature does for the user, in 1 or 2 sentences. Then how it works, then the files as paths.
- Diagrams are Mermaid: `sequenceDiagram` for flows, `stateDiagram-v2` for states, `flowchart` for structure, `erDiagram` for tables, `block-beta` for wireframes.
- Plain English, short sentences. Describe the code as it is now, no history.
- A new page goes in the table above.
- Size limits: `AGENTS.md`.
