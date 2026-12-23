# Recipe history

Decisions of the feature "Recipe version history" ([docs/features/recipe-history.md](../features/recipe-history.md)).

## 1. How long is the pause after which an old version is kept?

**Decision:** 3 hours, chosen by Roel on 22 Dec 2026 (from the autopilot question).

**Alternatives:**

- 3 hours (chosen): an afternoon and an evening of editing are two versions.
- 6 hours: about one version per day, but an evening mistake can also cost the afternoon's changes.
- 1 hour: less is lost, but a longer list with half-finished states.

**Why:** the plan says "a few hours".

**Undo:** easy, one number; versions already kept stay.

## 2. How many old versions does a recipe keep?

**Decision:** the newest 20, chosen by Roel on 22 Dec 2026 (from the autopilot question).

**Alternatives:**

- The newest 20 (chosen).
- All, for good: nothing is lost, but the database and its nightly copies keep growing.
- All of the last 12 months, as recipe views: an older recipe has no way back, and it needs a daily clean-up job.

**Why:** a limit on the database without a clean-up job.

**Undo:** easy to raise; versions already gone stay gone.

## 3. Where does the author open the history?

**Decision:** a row "History" in the More menu of the recipe page, chosen by Roel on 22 Dec 2026 (from the autopilot question).

**Alternatives:**

- A row in the More menu (chosen).
- A button on page 1 of the editor, next to Delete: close to where you edit, but that row already holds Back, the title and Delete.

**Why:** the top row stays as it is.

**Undo:** easy, markup only.

## 4. What does the page of an old version show?

**Decision:** the whole recipe as it was, with "(different now)" on each line or step that is not the same now, chosen by Roel on 22 Dec 2026 (from the autopilot question).

**Alternatives:**

- The whole recipe with marks (chosen).
- The whole recipe without marks: simplest, but you find the difference yourself.
- Only the differences, "Then" and "Now": quickest to compare, but no whole recipe, and moved steps are hard to pair up.

**Why:** the whole recipe stays readable and the differences stand out.

**Undo:** easy, one page.

## 5. Does Restore ask first?

**Decision:** no, it restores at once, chosen by Roel on 22 Dec 2026 (from the autopilot question).

**Alternatives:**

- No question (chosen).
- A question "Restore this version?": safer against a tap by accident, as a published recipe changes for everyone at once.

**Why:** the recipe as it is now is kept first, so nothing is lost.

**Undo:** easy, one dialog.

## 6. Does the dish photo belong to a version?

**Decision:** no, only the text, chosen by Roel on 22 Dec 2026 (from the autopilot question).

**Alternatives:**

- Only the text (chosen).
- The photo too: old photos then stay on the server as long as a version names them, and the photo backup grows.

**Why:** text is what gets lost by accident.

**Undo:** medium, the photo sweep must then know the versions.
