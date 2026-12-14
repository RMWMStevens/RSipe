# Docs and decision records

Source: the feature "Size scan and decisions into docs/decisions", on 2026-12-14. Only Roel's decisions are here.

## 1. Which size limit do the docs pages get?

**Decision:** a page over 20,000 bytes is split by topic, and new text aims at 15,000. The rule is in `CLAUDE.md` (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Split over 20,000 (chosen, recommended):** recipes.md (57,658 bytes) became 5 pages, login.md (26,656) 3 and cooking-mode.md (21,761) 2.
- 15,000 hard, like notes: every page at or under 15,000, which also trims or splits 9 more pages that were 3 to 8% over.
- Only the two worst: split recipes.md and login.md, with no written limit.

**Why:** a trim alone saves only 5 to 10%, because the text is mostly exact UI facts. The sizes and counts are those of the question, measured on `main` at `c744dbd`. **Undo:** cheap: one line in `CLAUDE.md`.

## 2. What happens to the long decision pages?

**Decision:** every record is trimmed to at most 1,000 characters, a replaced record is marked one way, and the four mixed pages are split by topic (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Trim and split by topic (chosen, recommended):** the 7 pages (127,800 bytes) became 25 topic pages, 1 to 11 KB each.
- Trim only: the same trim and marks, the 7 pages stay about 20 KB each.
- Mark replaced only: the text stays; only the 4 records that a later one replaces get a mark.

**Why:** records were up to 2,043 characters (also on `c744dbd`), with repeated source lines, quoted chats and back-story, and four pages held many topics against the README's "one page per topic". A trim keeps every number, date, option and decision. **Undo:** git history holds the old pages.

## 3. Which decisions from the notes become records?

**Decision:** every line in the RSipe project notes that names Roel as the decider is checked against the records, and each app decision without one gets a record (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Sweep all note lines (chosen, recommended):** options come from the autopilot answers where they exist.
- Only the 3 found: admin-only invites, draft-only ingredients hidden from other members' pickers, and building as if the database already holds data until go-live.
- Repo files only: write nothing from the notes.

**Why:** the notes' one-time trim cuts each decision line to 250 characters, so a decision with no record would lose its options. **Undo:** a record can be removed.

## 4. Are code files part of this feature?

**Decision:** no code change; the biggest hand-written code files are listed as "Seen nearby" with a split idea (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **List them as Seen nearby (chosen):** for Roel to pick later.
- No, docs only (recommended): only Markdown in the repo.
- Also split app.css: into a few files by area, with the head links, service worker and tests updated, and a start-time compare on the Zenfone.

**Why:** splitting code is a code change with its own risks: app.css (74,888 bytes) changes how the app loads and three tests that read it. **Undo:** n/a, nothing changed.
