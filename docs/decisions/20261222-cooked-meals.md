# Cooked meals

Decisions about marking a meal as cooked. The feature: [Cooked meals](../features/cooked-meals.md).

## 1. Where does "Cooked" go?

**Decision:** On the recipe page beside Start, at the end of cooking mode, and on the week plan (Roel, 2026-12-22, from the autopilot question).

**Alternatives:**
- These three places (chosen, recommended): mark it wherever you are.
- A row in the "+" menu instead of beside Start: a calmer page, one tap more, harder to find.
- Not in the week plan: less to build, but the plan never shows what was cooked.

**Why:** the button is where the member is when the meal is cooked.

**Undo:** easy, client only.

## 2. What does a tap on "Cooked" do?

**Decision:** it opens a sheet with who ate and the day, filled in (Roel, 2026-12-22, from the autopilot question).

**Alternatives:**
- The sheet (chosen, recommended): Cooked, then Save, and you can correct it.
- Saved at once with Undo: one tap, but no other people or day.
- Only for myself: nobody marks another, but all must tap.

**Why:** the people and the day are often different from the obvious ones.

**Undo:** easy.

## 3. How long is it kept who ate what?

**Decision:** 12 months (Roel, 2026-12-22, from the autopilot question).

**Alternatives:**
- 6 months (recommended): enough for "in a while", less data.
- 12 months (chosen): the same period as recipe views and planned meals.
- 3 months: least data, but 4 months ago counts as never.

**Why:** the same period as the other history keeps one rule for all of it.

**Undo:** a shorter period is easy; deleted rows don't come back.

## 4. Can a member turn it off?

**Decision:** yes, a switch "Remember what I ate" that starts on (Roel, 2026-12-22, from the autopilot question).

**Alternatives:**
- Starts on (chosen, recommended): as "Share my food rules"; off deletes what was kept.
- Starts off: most private, but suggestions do little until all turn it on.
- No switch: less to build, no way out but leaving.

**Why:** others can mark you, so you need a way out that is not leaving.

**Undo:** easy.

## 5. How does "Suggested" use both?

**Decision:** what someone eating had in the last 4 weeks goes to the bottom; above it fewest dislikes, best rated (none counts as 3 stars), longest ago (Roel, 2026-12-22, from the autopilot question).

**Alternatives:**
- This (chosen, recommended): favourites come back after 4 weeks.
- Longest ago first: simple, but recipes never cooked stay on top.
- A sort of its own "Not had lately": one order more.

**Why:** what you had lately is what you don't want suggested now; the rest keeps the old order.

**Undo:** easy, one sort rule.

**Replaces** [record 8 of Food rules](20261210-food-rules.md#8-what-do-suggestions-do-while-ratings-and-eaten-history-dont-exist), in part.
