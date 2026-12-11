# Decision records

One page per feature, one record per question that was settled: the question, what was chosen, the other options, and why. A friend who tests the app can read it and say whether they agree, without reading code.

Each record has:

- **Question:** what had to be decided, in plain words.
- **Decision:** what was chosen, who chose and when.
- **Alternatives:** every other option, with a short description and its trade-off, as the question showed it.
- **Why:** the reason and where it comes from (a note, a doc, a measured value).
- **Reversible?:** what changing it later costs.
- **Review:** one line per reviewer (agree, disagree, comment). Status: open, agreed or to change.

A record says where it comes from: "from the autopilot question" (the options are complete) or "from a note line" (the alternatives are missing and need filling in).

Files are named `yyyyMMdd-{feature}.md`, after the day the feature's first question was settled.

| Page | Feature |
|---|---|
| [20261208-database-backups.md](20261208-database-backups.md) | Copy before each migration, nightly copies off the server |
