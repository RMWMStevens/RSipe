# Docs and decision records

Source: the features "Size scan and decisions into docs/decisions" (2026-12-14) and "Seen nearby: docs size trims and splits" (records 5 and 6, 2026-12-21) and "Seen nearby: docs and comments" (records 7 and 8, 2026-12-22). Only Roel's decisions are here.

## 1. Which size limit do the docs pages get?

**Decision:** a page over 20,000 bytes is split by topic, and new text aims at 15,000. The rule is in `CLAUDE.md` (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Split over 20,000 (chosen, recommended):** recipes.md (57,658 bytes) became 5 pages, login.md (26,656) 3 and cooking-mode.md (21,761) 2.
- 15,000 hard, like notes: every page at or under 15,000, which also trims or splits 9 more pages that were 3 to 8% over.
- Only the two worst: split recipes.md and login.md, with no written limit.

**Why:** a trim alone saves only 5 to 10%, because the text is mostly exact UI facts. The sizes and counts are those of the question, measured on `main` at `c744dbd`. **Undo:** cheap: one line in `CLAUDE.md`.

**Replaced by** [record 5](#5-what-happens-to-decision-pages-over-20000-bytes) (2026-12-21), in part: the limit holds for decision pages too.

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

## 5. What happens to decision pages over 20,000 bytes?

**Decision:** split both by topic, and the 20,000-byte limit in `CLAUDE.md` holds for decision pages too (Roel, 2026-12-21, from the autopilot question).

**Alternatives**
- **Split both (chosen, recommended):** Navigation (25,093 bytes, 33 records) and Delivery (21,847 bytes, 28 records). Moved and later records get new numbers, so older notes and PR texts can point at the wrong one.
- Split only Delivery, which clearly holds two topics, and keep the rule.
- Split neither, as the rule said: all record numbers stay.

**Why:** the rule was unclear to chats, which already treated decision pages as limited. **Undo:** possible, but the numbers change again.

**Replaces** [record 1](#1-which-size-limit-do-the-docs-pages-get) in part.

## 6. Which docs pages does the size trim split?

**Decision:** the four listed pages, and `food-rules.md` and `navigation.md` too (Roel, 2026-12-21, from the autopilot question).

**Alternatives**
- **Split those two as well (chosen, recommended):** both are less than 1,000 bytes under the limit (19,508 and 19,028), so one or two text edits put them over.
- Only the four listed: a smaller PR.

**Why:** otherwise a feature PR has to split them. **Undo:** easy, git history holds the old pages.

## 7. How do the full docs indexes get room for new pages?

**Decision:** the limit of `docs/README.md` and `docs/decisions/README.md` goes from 10,000 to 15,000 bytes (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Raise to 15,000 (chosen, recommended):** one line in `CLAUDE.md` and one in the decisions README, no text goes. A chat that reads an index reads up to 5,000 bytes more.
- Trim, keep 10,000: drop the Requirements column of the docs index and cut each topic text to about 60 characters. Full again after roughly 10 rows.
- Both: the most room, but a shorter text makes a topic harder to find.

**Why:** the indexes had 9,997 and 9,990 bytes. Seven commits since 2026-12-14 only trimmed the docs index, and the decisions index grew from 31 to 50 rows in those 8 days. **Undo:** easy, two lines plus a trim.

## 8. Which pages close to the 20,000-byte limit get smaller?

**Decision:** all five: Search, Photos, and the decision pages Navigation, Start speed and Recipes (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **All five (chosen, recommended):** Search and Photos each get a second page. 11 records move to the topic page where they fit better, and get new numbers.
- Only the four in the review's list: Recipes stays, with 688 bytes left.
- Only Search and Photos: every record keeps its number, and the three decision pages stay almost full.
- None now: the feature PR that crosses the limit does the split.

**Why:** all five are less than 1,000 bytes under the limit, as the two extra pages of [record 6](#6-which-docs-pages-does-the-size-trim-split) were. **Undo:** possible, but the record numbers change again.
