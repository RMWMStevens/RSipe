# Public repository

Source: project notes, the feature "Copyright notice and public readiness". Dates: 2026-12-22. Only Roel's decisions are here.

## 1. Should the repo be public, for free build minutes?

**Decision:** yes, only for the free GitHub Actions minutes (Roel, 2026-12-22, from a note line).

**Alternatives**
- **Public (chosen):** standard runners are free and unlimited. Anyone can read the code, the docs and the history.
- Stay private: nothing to read, but CI has to fit in the paid minutes.

**Why:** too few minutes while private. **Undo:** going private again is one setting, but copies others made stay.

**Replaces** [record 14 of Delivery and CI](20261206-delivery-and-ci.md#14-should-the-repo-go-public-later-if-build-minutes-run-short).

## 2. Under which licence is the code public?

**Decision:** none: a `LICENSE` with "All rights reserved", and code from others is not merged (Roel, 2026-12-22, from a note line).

**Alternatives**
- **All rights reserved (chosen):** others may view and fork it on GitHub, nothing else. Third-party parts keep their own licences.
- MIT or Apache-2.0: anyone may reuse the code, also in a paid product, with credit.
- AGPL-3.0: reuse only when the source of the result is shared too.

**Why:** public only for the minutes; no reuse wanted. **Undo:** a licence can be added later, but one that was given can't be taken back.

## 3. Which history does the public repo get?

**Decision:** the filtered Git history, in a new repo under the old name; this repo is renamed and stays private (Roel, 2026-12-22, from the chat).

**Alternatives**
- **Filtered history, new repo (chosen):** keeps the history without the server details. Links to old pull requests stop working.
- A new repo with one first commit: the simplest way to leave everything old behind, but no history.
- This repo made public: its old pull request refs would keep all old text readable.

**Why:** Roel asked to keep the history. **Undo:** the private repo stays as it is.

## 4. Which server details leave the repo?

**Decision:** the server's host name with its SSH user, the home server's name, restart time and backup times, the admin panel and the other sites on the server (Roel, 2026-12-22, from a note line).

**Alternatives**
- **Take them out (chosen):** the docs use placeholders such as `{server}`, and the backup script reads the login from a file.
- Leave them: nothing to change, but the host name leads to the server behind Cloudflare.

**Why:** a public repo is read by strangers. **Undo:** easy, but not for what was once public.

## 5. Do the decision records stay in the public repo?

**Decision:** yes (Roel, 2026-12-22, from a note line).

**Alternatives**
- **Keep them in `docs/decisions/` (chosen):** the rules and links keep working; the records name Roel and quote him.
- Move them to the private notes: nothing personal is public, but the rules and many links change.

**Why:** the repo's rules use them. **Undo:** easy to move later, but what was public stays known.
