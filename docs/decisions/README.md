# Decision records

One page per topic (backups, login, search, ...), one record per question that was settled: the question, what was chosen, the other options, and why. A friend who tests the app can read it and say whether they agree, without reading code.

Each record is short but exact: every number, price, date and name stays, and the prose around them goes. It has:

- **Heading:** the question in plain words, on one line.
- **Decision:** one sentence: what was chosen, who chose, the date (no time).
- **Alternatives:** one bullet per option, the chosen one first and marked "(chosen)": what it is, and its trade-off, in one or two short sentences. When the options were not recorded, one line: "Not recorded, to fill in with Roel."
- **Why:** one or two sentences, with the source (a note, a doc, a measured value) only when a reader needs it to check.
- **Undo:** what changing it later costs, in a few words.

A friend who reviews can add a line `Review: {name} agrees / disagrees / comment` under a record. There is no empty review line.

Only decisions the project owner made are recorded: a question he answered, or something he said. The many small choices Claude makes alone stay in the feature's note, so the pages stay short and every record is one he can stand behind. When Claude's choice changes what the app does and he may want to undo it, Claude asks him, and his answer becomes a record.

A record says where it comes from: "from the autopilot question" (the options are complete) or "from a note line" (the alternatives are missing and need filling in).

Files are named `yyyyMMdd-{topic}.md`, after the day of the topic's first decision, so they sort by date. There is one file per topic: never a second file for the same topic. A later decision on the same topic goes into the same page, with its own date in the record. A topic page holds the decisions of every feature that touched the topic; the feature is named in each record's source line.

| Page | Topic |
|---|---|
| [20261206-access-and-accounts.md](20261206-access-and-accounts.md) | Email-code login, who sees which recipe, read-only share links (with the words the share page shares with the app) |
| [20261206-hosting-logging-and-delivery.md](20261206-hosting-logging-and-delivery.md) | Where the app runs, speed and start screen, logging and monitoring, delivery and CI, code standards |
| [20261207-look-language-and-install.md](20261207-look-language-and-install.md) | Install page, light mode, Dutch and English (with the Settings page), printing, photos, navigation (back button, page title, editor page count, top bar link, "Loading…", the Delete bin), editor spacing, the app logo |
| [20261207-recipe-data.md](20261207-recipe-data.md) | Recipes and ingredients, units, import, amounts in steps, variations, diet and allergen icons |
| [20261208-cooking-and-using-recipes.md](20261208-cooking-and-using-recipes.md) | Cooking mode, step timers, shopping list, food rules, search and filters, sorting and pinned recipes, the Start button and batches |
| [20261208-database-backups.md](20261208-database-backups.md) | Copy before each migration, nightly copies off the server |
| [20261213-motion.md](20261213-motion.md) | Where the app moves, how a page change looks, closing, the stutter test |
