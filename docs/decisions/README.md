# Decision records

One page per topic (backups, login, search, ...), one record per question that was settled: the question, what was chosen, the other options, and why. A friend who tests the app can read it and say whether they agree, without reading code.

Each record has:

- **Question:** what had to be decided, in plain words.
- **Decision:** what was chosen, who chose and when.
- **Alternatives:** every other option, with a short description and its trade-off, as the question showed it.
- **Why:** the reason and where it comes from (a note, a doc, a measured value).
- **Reversible?:** what changing it later costs.
- **Review:** one line per reviewer (agree, disagree, comment). Status: open, agreed or to change.

A record says where it comes from: "from the autopilot question" (the options are complete) or "from a note line" (the alternatives are missing and need filling in).

Files are named `yyyyMM-{topic}.md`, after the month of the topic's first decision, so they sort by month. A later decision on the same topic goes into the same page, with its own date in the record. A topic page holds the decisions of every feature that touched the topic; the feature is named in each record's source line.

| Page | Feature |
|---|---|
| [202612-access-and-accounts.md](202612-access-and-accounts.md) | Email-code login, who sees which recipe, read-only share links |
| [202612-cooking-and-using-recipes.md](202612-cooking-and-using-recipes.md) | Cooking mode, step timers, shopping list, food rules, search and filters |
| [202612-database-backups.md](202612-database-backups.md) | Copy before each migration, nightly copies off the server |
