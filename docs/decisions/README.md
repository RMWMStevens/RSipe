# Decision records

One page per topic (backups, login, search, ...), one record per question that was settled: the question, what was chosen, the other options, and why. A friend who tests the app can read it and say whether they agree, without reading code.

Each record has:

- **Question:** what had to be decided, in plain words.
- **Decision:** what was chosen, who chose and when.
- **Alternatives:** every other option, with a short description and its trade-off, as the question showed it.
- **Why:** the reason and where it comes from (a note, a doc, a measured value).
- **Reversible?:** what changing it later costs.
- **Review:** one line per reviewer (agree, disagree, comment). Status: open, agreed or to change.

Only decisions the project owner made are recorded: a question he answered, or something he said. The many small choices Claude makes alone stay in the feature's note, so the pages stay short and every record is one he can stand behind. When Claude's choice changes what the app does and he may want to undo it, Claude asks him, and his answer becomes a record.

A record says where it comes from: "from the autopilot question" (the options are complete) or "from a note line" (the alternatives are missing and need filling in).

Files are named `yyyyMMdd-{topic}.md`, after the day of the topic's first decision, so they sort by date. There is one file per topic: never a second file for the same topic. A later decision on the same topic goes into the same page, with its own date in the record. A topic page holds the decisions of every feature that touched the topic; the feature is named in each record's source line.

| Page | Topic |
|---|---|
| [20261206-access-and-accounts.md](20261206-access-and-accounts.md) | Email-code login, who sees which recipe, read-only share links |
| [20261206-hosting-logging-and-delivery.md](20261206-hosting-logging-and-delivery.md) | Where the app runs, speed and start screen, logging and monitoring, delivery and CI |
| [20261207-look-language-and-install.md](20261207-look-language-and-install.md) | Install page, light mode, Dutch and English, printing, photos |
| [20261207-recipe-data.md](20261207-recipe-data.md) | Recipes and ingredients, units, import, amounts in steps, variations |
| [20261208-cooking-and-using-recipes.md](20261208-cooking-and-using-recipes.md) | Cooking mode, step timers, shopping list, food rules, search and filters |
| [20261208-database-backups.md](20261208-database-backups.md) | Copy before each migration, nightly copies off the server |
