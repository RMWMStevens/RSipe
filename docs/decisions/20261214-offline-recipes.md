# Offline recipes

Source: the features "My recipes, Find recipes and offline recipes", "Seen nearby: server, photos and telemetry" and "Seen nearby: client and app code tidy", 2026-12-14 (records 1 to 7), and the change stage of "Shared recipe page: soft tiles and chips", 2026-12-23 (record 8, from the autopilot question). Only Roel's decisions are here.

## 1. Does the device keep the recipes for use without a connection?

**Decision:** yes: the device downloads a full copy of the recipes on the start screen, so they open without a connection (Roel, 2026-12-14, from a note line at the hand-over; alternatives from Roel, 2026-12-18).

**Alternatives**
- **Download them (chosen):** nothing to ask for: the recipes are there when the signal is not.
- **Online only:** no copy on the device. Less storage, but no recipes in a kitchen or shop without signal.
- **Only recipes opened before:** keep what the user viewed. Less data, but a recipe never opened is missing offline.
- **Only pinned recipes:** the user picks what to keep by pinning. Small, but needs a step in advance.

**Why:** use recipes later, in a kitchen or a shop with no signal. **Undo:** easy: remove the sync. The copies go at sign-out.

## 2. Which recipes does the device keep?

**Decision:** the member's own recipes and the ones they pinned (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Own and pinned (chosen, recommended):** one rule that matches the start screen.
- Also the last 20 recipes opened from others, with a disconnected icon on the Find cards that are not kept: more to keep and a second rule.
- Only the member's own: a pinned recipe of someone else needs a connection.

**Why:** one simple rule. **Undo:** easy: one rule of the sync.

**Replaced by** [record 4 of Groups](20261214-groups.md#4-do-offline-copies-include-the-recipes-of-my-groups) (2026-12-14), in part: the copies also hold the recipes of the member's groups.

## 3. Do the offline copies include photos?

**Decision:** yes, the small and the large file of the dish photo and the box photo (Roel, 2026-12-14, from the autopilot question). The sync keeps them after the copies ([Offline recipes](../features/offline-recipes.md#photos)).

**Alternatives**
- **Small and large (chosen):** the same photos as online. Up to about 270 MB for 300 recipes, worst case.
- Small only (the recommended option): about 36 MB for 300 recipes, worst case. The recipe page shows a smaller photo.
- No photos offline: text only.

**Why:** the same photos offline as online. **Undo:** easy: delete the large files.

## 4. How does a copy on another device learn of a photo or a contributed variation change?

**Decision:** a new recipe counter, `ContentStamp`, raised by those changes and compared by the sync (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **New stamp (chosen):** one field with one job. It needs an additive migration, and each device fetches its copies once.
- Reuse `UpdatedAt`: no migration, but the contributed-variation refresh reads it as "changed since".
- Leave it and record it: a copy keeps old variations until the recipe is opened online or the author saves.

**Why:** raising `Version` itself would break the editor after its own photo upload and the contributors' saves (409), cost a paid translation per change and drop the cooking places. **Undo:** easy: stop using the stamp; the column stays.

## 5. Does a start that is signed out clear the offline copies again?

**Decision:** no, when the device kept "signed out" after a clean clear. A start with a 401 then makes no clear (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Skip after a clean clear (chosen):** "signed out" is stored only then. A failed clear or an unknown state still clears.
- Measure the cost on the Zenfone first.
- Leave as is: the clear loads `copies.js` and opens IndexedDB at each signed-out start, and finds nothing. Safest, and rare.

**Why:** nothing writes copies while signed out, except a sync of another open tab that was mid-fetch. **Undo:** easy: drop the stored flag.

## 6. What does the app show for an offline copy in an older format?

**Decision:** nothing: the copy counts as missing, and the usual "No connection, try again" shows (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Treat it as missing (chosen):** the next sync replaces the copy.
- Keep showing it with empty fields.

**Why:** never show a recipe with parts missing. The sync already checks the format. **Undo:** easy: one check in `RecipeCopyStore.GetAsync`.

## 7. What does a 401 in the sync do?

**Decision:** it ends the session, as the other calls do (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **End the session (chosen):** a sync in a second tab that was mid-fetch when the first tab signed out keeps a copy for the signed-out member only when its last fetch was already answered 200 when the other tab signed out.
- Only stop the sync (as built): the session stays open in that tab and a late copy can be written.
- Design it first: a row in Bugs and changes.

**Why:** a signed-out member's recipes must not stay on the device. **Undo:** easy: one call in `RecipeCopies`.

## 8. Can a copy write that was in flight when the member switched land after the clear?

**Decision:** no: the copy and photo writes and the clear take the store's gate, so a write lands before the clear's delete or is refused by its epoch check (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **Gate the writes against the clear (chosen):** a lock in `RecipeCopyStore` orders them; the member-switch test waits for the clear and opens the page off the start screen, so no keep is in flight.
- Fix only the test: no background keep in flight at the switch. The race stays in the app: the next member can see the previous member's recipes, which hold notes.

**Why:** the member-switch test failed 3 of 10 full check runs; a write in flight during the switch can land after the clear. **Undo:** easy: drop the gate.
