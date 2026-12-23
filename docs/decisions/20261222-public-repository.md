# Public repository

Source: project notes, the features "Copyright notice and public readiness" and "Security review fixes". Dates: 2026-12-22. Only Roel's decisions are here.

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

**Stays in:** the user name, which is the site's name, in the server commands, and the start hour in the backup script.

## 5. Do the decision records stay in the public repo?

**Decision:** yes (Roel, 2026-12-22, from a note line).

**Alternatives**
- **Keep them in `docs/decisions/` (chosen):** the rules and links keep working; the records name Roel and quote him.
- Move them to the private notes: nothing personal is public, but the rules and many links change.

**Why:** the repo's rules use them. **Undo:** easy to move later, but what was public stays known.

## 6. Where do cup weights and days fresh come from?

**Decision:** USDA FoodData Central and USDA FoodKeeper, both CC0; a value they lack is removed and listed, never guessed (Roel, 2026-12-22, from a note line).

**Alternatives**
- **USDA (chosen):** free to publish; US foods and US advice.
- Keep King Arthur and Voedingscentrum: no work, but no clear right to publish their values.
- Ask their permission: keeps the Dutch advice, but it can take weeks or be refused.

**Why:** a public repo may only hold data that can be published. **Undo:** a new seed file and migration.

**Replaces** [record 8 of Week plan](20261215-week-plan.md#8-where-do-the-days-fresh-values-come-from), in part.

## 7. Do the old seed files keep the replaced values?

**Decision:** no, they are emptied of the King Arthur and Voedingscentrum values (Roel, 2026-12-22).

**Alternatives**
- **Empty them (chosen):** a database ends the same, because a later migration writes every value. It breaks the rule that a used seed file never changes, this once.
- Keep the old files: the public repo publishes the old values until the planned new baseline migration.

**Why:** the values leave the repo, and the history filter can then take them out of the history. **Undo:** the private repo keeps the old files.

## 8. Who adds the deploy secrets that auto mode blocked?

**Decision:** Claude, with the values of the repo variables of the same name; nothing is deleted (Roel, 2026-12-22).

**Alternatives**
- **Claude adds them (chosen):** no step for Roel before the merge.
- Roel adds them on GitHub: the pull request waits for that step.

**Why:** without them the deploy after the merge fails. **Undo:** delete the two secrets.

## 9. How does the FoodKeeper file get here?

**Decision:** Roel downloads it in the browser (Roel, 2026-12-22).

**Alternatives**
- **Roel downloads it (chosen):** the file the publisher serves; one step for Roel.
- Claude fetches the Internet Archive copy: no step for Roel, but a copy that may be old; auto mode had blocked it.
- Keep days fresh out of this change: the Voedingscentrum values would stay.

**Why:** the publisher's site refused the automated download. **Undo:** not needed; the values are in a seed file.

## 10. FoodKeeper gives a range. Which end does the app use?

**Decision:** the shortest (Roel, 2026-12-22).

**Alternatives**
- **Shortest (chosen):** a warning may come early, not late. It follows the earlier values.
- Middle: fewer early warnings.
- Longest: fewest warnings, and food can be bad before one shows.

**Why:** the safe side. **Undo:** a new seed file and migration.

## 11. Is `main` protected before the repo goes public?

**Decision:** yes, at once: `main` takes only pull requests (no force push, no delete), and Actions may only be GitHub's own, pinned to a commit (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Both now (chosen):** a push to `main` deploys, so nobody pushes there directly. All actions in use already fitted.
- Only the Actions setting now: the rule on `main` waits for the switch to public.
- Neither now: both wait for the switch.

**Why:** anyone with write access could push to `main`, which deploys at once. **Undo:** two repo settings.
