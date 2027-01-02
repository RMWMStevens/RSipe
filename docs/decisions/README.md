# Decision records

One page per topic (backups, login, search, ...), one record per question that was settled: the question, what was chosen, the other options, and why. A friend who tests the app can read it and say whether they agree, without reading code.

Each record is short but exact: every number, price, date and name stays, and the prose around them goes. It is at most 1,000 characters, from its heading to its last line. It has:

- **Heading:** the question in plain words, on one line, numbered from 1 on its page, in the order the records were added (a new record goes at the end).
- **Decision:** one sentence: what was chosen, who chose, the date (no time).
- **Alternatives:** one bullet per option, the chosen one first and marked "(chosen)": what it is, and its trade-off, in one or two short sentences. When the options were not recorded, one line: "Not recorded, to fill in with Roel." When none were weighed (a wish), one line: "No other options were weighed: Roel's wish."
- **Why:** one or two sentences, with the source (a note, a doc, a measured value) only when a reader needs it to check.
- **Undo:** what changing it later costs, in a few words.

A friend who reviews can add a line `Review: {name} agrees / disagrees / comment` under a record. There is no empty review line.

Only decisions the project owner made are recorded: a question he answered, or something he said. The many small choices Claude makes alone stay in the feature's note, so the pages stay short and every record is one he can stand behind. When Claude's choice changes what the app does and he may want to undo it, Claude asks him, and his answer becomes a record.

A record says where its decision comes from: "from the autopilot question" or "from a note line". The Decision line may add where the alternatives come from: "alternatives from Roel, {date}", "the design question" or "the note". The page header names the features whose decisions it holds.

## Pages and links

Files are named `yyyyMMdd-{topic}.md`, after the day of the topic's first decision, so they sort by date. There is one file per topic: never a second file for the same topic. A later decision on the same topic goes into the same page, with its own date in the record. Start a new page only for a new topic, and add it to the table below. This page stays at or under 15,000 bytes.

Link to another record with its number and page title, and the anchor of its heading, as in [record 6 of Navigation and the recipe page top row](20261210-navigation.md#6-which-words-go-on-the-back-buttons). On the same page the link is just the anchor. Never write a bare "record 6".

## A record that a later one replaces

Both records get one line at their end, so a reader finds the change from either side:

- The old record: `**Replaced by** {link to the record} ({date}): {what changed}.` For example, the end of the record linked above.
- The new record: `**Replaces** {link to the record}.` For example, the end of [record 9 of the same page](20261210-navigation.md#9-how-does-the-recipe-pages-top-row-fit-the-pin-button).
- When only part changes, add `, in part` after the date and after the new record's link.

The old record keeps its text. A record that only builds on another has no mark.

## Pages

| Page | Topic |
|---|---|
| [20261206-access-and-accounts.md](20261206-access-and-accounts.md) | Email-code login, who invites, the mail service and the mail sender's connect, who sees which recipe, read-only share links, the words the share page and the app share, asking again who is signed in, the admin's parts, what is in sight before deleting an account |
| [20261206-delivery-and-ci.md](20261206-delivery-and-ci.md) | How a release reaches the server, CI, build minutes, the .NET SDK |
| [20261206-hosting.md](20261206-hosting.md) | Where the app runs, Cloudflare, Apache, the domain, the landing and down page, the socket, what the app's service may see and use, request and release size |
| [20261207-install-page.md](20261207-install-page.md) | The install page and the landing page: what they show, colours, iPad steps, device test, the app's install banner, the landing page's words, list of features and pictures |
| [20261207-code-standards-and-tests.md](20261207-code-standards-and-tests.md) | Code standards, code comments, the tests' database and files |
| [20261207-language.md](20261207-language.md) | Dutch and English, the Settings page, the language of a recipe |
| [20261207-logging-and-monitoring.md](20261207-logging-and-monitoring.md) | Logs, traces, alerts, OpenObserve's ports, share codes in Apache's log |
| [20261207-recipes.md](20261207-recipes.md) | Recipes and ingredients, the editor, the start screen |
| [20261207-start-speed.md](20261207-start-speed.md) | The download budget, partial AOT and its start list, the start animation, keeping Blazor, the start-time check |
| [20261208-cooking-mode.md](20261208-cooking-mode.md) | Cooking mode, full screen and swipe |
| [20261208-database-backups.md](20261208-database-backups.md) | Copy before each migration, nightly copies off the server and their encryption, the database before go-live |
| [20261208-import-and-units.md](20261208-import-and-units.md) | Recipe import, units, British units |
| [20261215-photo-import.md](20261215-photo-import.md) | Photo import, the Import page and its tab order |
| [20261208-ingredients-in-steps.md](20261208-ingredients-in-steps.md) | Ingredient names and amounts in steps, the missing-ingredients list |
| [20261208-light-mode.md](20261208-light-mode.md) | Light and dark theme |
| [20261208-printing.md](20261208-printing.md) | The printed recipe |
| [20261208-search-and-filters.md](20261208-search-and-filters.md) | Search box, filters, search on the device |
| [20261208-step-timers.md](20261208-step-timers.md) | Step timers |
| [20261209-variations.md](20261209-variations.md) | Variations, also those that members contribute |
| [20261210-food-rules.md](20261210-food-rules.md) | Diet and allergen rules, guest rules, the highest spice level, warnings, icons |
| [20261210-navigation.md](20261210-navigation.md) | Back button, page title, top row, More menu, Back after a save or import |
| [20261210-photos.md](20261210-photos.md) | Dish photo and box photo |
| [20261210-shopping-list.md](20261210-shopping-list.md) | The shopping list, also the shared text grouped by store |
| [20261211-batches.md](20261211-batches.md) | The Start button and batches |
| [20261213-buttons-and-focus.md](20261213-buttons-and-focus.md) | The Delete bin and its question, no text links, the Close and "Keep it" buttons, no dots, buttons off during a call, focus |
| [20261213-motion.md](20261213-motion.md) | Page transitions, closing, the stutter test |
| [20261213-pins-and-sorting.md](20261213-pins-and-sorting.md) | Pins, added recipes, Mine / Others, the title count, sorting, recently used views |
| [20261214-app-logo.md](20261214-app-logo.md) | The logo and app icon |
| [20261214-app-updates.md](20261214-app-updates.md) | A new app version applies by itself: when, how long after a start, what blocks it, what shows while it updates, pull-to-refresh |
| [20261214-diet-and-allergen-icons.md](20261214-diet-and-allergen-icons.md) | The diet and allergen row: where it shows, which diets, the chips |
| [20261214-big-file-splits.md](20261214-big-file-splits.md) | Splitting big files: the order of the work, `app.css`, `RecipeOrchestrator`, the client files |
| [20261214-docs-and-decision-records.md](20261214-docs-and-decision-records.md) | Size limits for docs pages and decision records, the sweep of the project notes |
| [20261214-groups.md](20261214-groups.md) | Groups: their recipes, who changes them, invites, offline copies, food rules, sharing, the default group, who's eating, Save buttons, invitation notices |
| [20261214-long-press.md](20261214-long-press.md) | A long press: only recipe text selects, no tap box, no browser menu; the source link |
| [20261214-offline-recipes.md](20261214-offline-recipes.md) | Offline recipes: what the device keeps, and the photos |
| [20261214-translations.md](20261214-translations.md) | Recipe translations: service and model, when a reader sees it, corrections, what is translated, Flash preview, PR split, unit words, the check and fix call |
| [20261215-barcode-scan.md](20261215-barcode-scan.md) | Barcode scan: what a scan does, the ingredients, the reader on devices without one, the shared cooking time, the allergens of Open Food Facts |
| [20261215-loading.md](20261215-loading.md) | Loading: waiting pages, import wait, ingredient list |
| [20261215-spam-and-abuse.md](20261215-spam-and-abuse.md) | The check on save for links, contact details and invisible characters; insults and food safety |
| [20261215-swaps.md](20261215-swaps.md) | Swaps: who fills them, how they meet variations, Make it and the list mark, no mockup |
| [20261215-week-plan.md](20261215-week-plan.md) | The week plan: who owns a plan, how a day is laid out, the freezer reminder and what it holds, shopping days, the freshness warning, the day cards and picking a day or a recipe |
| [20261218-admin-ingredients.md](20261218-admin-ingredients.md) | The admin's ingredient page: what can change, remove with a replacement, the author's note, former members, food rules, steps |
| [20261218-nutrition.md](20261218-nutrition.md) | Nutrition per recipe: the NEVO table, values, portion, uncounted lines, where it shows, admin's link, weights per piece, folded look, NEVO checks, added foods |
| [20261218-wide-layout.md](20261218-wide-layout.md) | Wide layout: which screens and window sizes, foldables, the top bar and its width, the tablet check, admin pages, banners, the column of the app pages, account, groups, food rules, settings, week plan and shopping list |
| [20261220-photo-import-jobs.md](20261220-photo-import-jobs.md) | Import in the background: the wait, up to 3 photos, the Home cards, the job table, no stop, how long a job stays, the push |
| [20261221-offline-use.md](20261221-offline-use.md) | Offline use: adding and editing, the notice and icon, drafts, conflicts, device-first saves, kept photos, the 30 s call timeout |
| [20261222-app-style.md](20261222-app-style.md) | Looks, accent, text size, buttons, pull, audit points, the shared recipe page, which places turn blue, the colour of the name "RSipe" |
| [20261222-ci-runs.md](20261222-ci-runs.md) | What a CI run checks, the deploy runner |
| [20261222-copy-a-recipe.md](20261222-copy-a-recipe.md) | Copying another member's recipe: which recipes, the variations, the photo, the "Based on" line |
| [20261222-join-requests.md](20261222-join-requests.md) | Join requests: where the form stands, the check question on it, the list email, the admin's switch, how long a request is kept, the notification's words |
| [20261222-main-navigation.md](20261222-main-navigation.md) | Bottom or top bar |
| [20261222-personal-notes.md](20261222-personal-notes.md) | Personal notes on recipes: who reads them, one note, where they show, offline, deletion |
| [20261222-ratings.md](20261222-ratings.md) | Ratings: what a rating belongs to, the one number, where it shows, who sees the stars, own recipes |
| [20261222-cooked-meals.md](20261222-cooked-meals.md) | Cooked meals: where the Cooked button goes, what a tap does, how long it is kept, the member's switch, how Suggested uses it, a marked meal's button, Apache's access log, whose meals "Last cooked" counts, what is in sight at Cooked |
| [20261222-public-repository.md](20261222-public-repository.md) | Why the repo is public, its licence, its history, the server details left out, what protects `main` |
| [20261222-recipe-history.md](20261222-recipe-history.md) | Older versions of a recipe: when one is kept, how many, where History is, restoring |
| [20261222-seasons.md](20261222-seasons.md) | Seasons on recipes |
| [20261222-sheets.md](20261222-sheets.md) | Sheets: which forms open in one, Filters and Sort on a PC, no swipe down |
| [20261222-short-messages.md](20261222-short-messages.md) | The short message at the bottom of the window: its look, Undo after a removal |
| [20261223-at-home.md](20261223-at-home.md) | The At home list: what it replaces, how an amount is kept, whose list it is, planning, the freezer tick, ready items and notes |
| [20261223-wiki-from-docs.md](20261223-wiki-from-docs.md) | The wiki generated from the docs, on each push to main that changes them |
| [20261223-supermarket-offers.md](20261223-supermarket-offers.md) | Supermarket offers: the ranking, where they show, the name, the stores, the logos, the button, deals, which recipes and ingredients, the week plan's line, when the server fetches, where the fetch at startup runs, store names on the shopping list |
| [20261223-cooking-statistics.md](20261223-cooking-statistics.md) | The Statistics page: what it shows, its look, whose meals and which offers count, a shared meal, best rated |
| [20261223-diet-and-allergen-filters.md](20261223-diet-and-allergen-filters.md) | The diet and allergen filters: which recipes they show, a recipe with an ingredient without a label |
| [20261224-download-size.md](20261224-download-size.md) | What is cut from the first download, and its budget from 2026-12-24 on |
| [20261224-recipe-tags.md](20261224-recipe-tags.md) | The style and spice tags on recipes: who picks the spice level, where the tags show, the Dutch words |
| [20261225-back-and-quitting.md](20261225-back-and-quitting.md) | What Back does, the question before the installed app closes, a recipe's way back to the week plan and shopping list |
| [20261225-short-texts-and-info-button.md](20261225-short-texts-and-info-button.md) | Where a longer explanation goes, how the (i) looks |
| [20261230-agents-md.md](20261230-agents-md.md) | The repo's instruction file for coding chats: `AGENTS.md` instead of `CLAUDE.md` |
| [20270102-admin-recipe-edits.md](20270102-admin-recipe-edits.md) | The admin's edits of other members' recipes: what may be changed, what the author hears, older versions |
