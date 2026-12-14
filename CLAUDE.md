# RSipe

## Docs

`docs/` describes the code on `main`: one page per feature, with Mermaid diagrams. The index and the page conventions are in `docs/README.md`.

- A PR that changes what the app does, how it is built or how it is deployed updates the `docs/` pages it affects, in the same PR. A new feature gets its own page, listed in the index.
- Before you open a PR or push to one, find the pages to check: `git diff --name-only origin/main...HEAD`, then search `docs/` for each changed path. Each page ends with the files it describes. Read each page you find against the new code.
- Check that every Mermaid block still renders and every relative link still works.
- When no page needs a change, say so in the PR description.
- Size limits, checked with `wc -c`: a page in `docs/` (outside `docs/decisions/`) over 20,000 bytes is split by topic, and new text aims at 15,000. A README (`docs/README.md`, `docs/decisions/README.md`) stays at or under 10,000 bytes. Every page is listed in its index.

## Decision records

Every decision Roel makes in design or build (a question he answers, or something he says) gets a record on its topic page in `docs/decisions/`, in the same PR: the question, the decision with when, every alternative, why, and whether it can be undone. Claude's own small choices stay in the note, not in the records. The format and the naming are in `docs/decisions/README.md`. Add to the topic's page; start a new page only for a new topic.

A record is at most 1,000 characters, from its heading to its last line. A page that holds a record over the limit is trimmed in the same PR. A record that a later decision replaces is marked the way `docs/decisions/README.md` says.

## CI

CI runs only on `main` and when started by hand, because GitHub Free's Actions minutes are limited. Before a PR leaves draft, run the checks in `docs/features/deployment.md`, "Checks before a merge", and name the results in the PR's Verification.
