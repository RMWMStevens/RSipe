# Short messages

Decisions about the short message at the bottom of the window. The feature: [Short messages](../features/short-messages.md).

## 1. How does a short message look?

**Decision:** A dark bar on a light page, a light bar on a dark page (Roel, 2026-12-22, from the autopilot question).

**Alternatives:**
- That bar (chosen, recommended).
- A card in the page's colours.

**Why:** It stands out, as in Android apps. A card is calmer and easier to miss.

**Undo:** Easy: CSS only.

## 2. Does a message offer Undo after a removal?

**Decision:** Yes, for a recipe on the shopping list and for a meal in the week plan, and the question "Remove this meal from the plan?" goes (Roel, 2026-12-22, from the autopilot question). It is built: see [Short messages](../features/short-messages.md#undo).

**Alternatives:**
- Both (chosen).
- Only the shopping list (recommended: small, the list is on the device).
- No Undo now.

**Why:** Roel's pick: one tap less, and a mistake is easy to repair.

**Undo:** Easy: the question can come back.
