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

## 6. Does a marked meal keep the Cooked button?

**Decision:** a marked meal of the last 7 days keeps the Cooked button next to its tick (Roel, 2026-12-24, from the autopilot question).

**Alternatives:**
- Keep the button (chosen, recommended): R10 gives the button to every meal of those days, and a member can still add a person later.
- Hide the button when marked: matches the mockup, but a person can no longer be added to an already marked meal from the week page.

**Why:** the tick says it was marked, and the button still allows a correction.

**Undo:** easy, client only: hide the button when the meal is marked.

## 7. May Apache's access log hold the cooked pick?

**Decision:** yes, as the named exception: the app's own logs, spans and metrics stay clean, and the access log keeps the people call's query string next to the recipe id (Roel, 2026-12-24, from the autopilot question).

**Alternatives:**
- Name the exception (chosen, recommended): as [record 8 of Logging and monitoring](20261207-logging-and-monitoring.md#8-may-apaches-access-log-for-rsipecom-keep-the-query-string) allows and food-rules does for `fits=1`; no code change.
- Move the pick out of the URL: the access log would hold no user ids next to a recipe id, but the call needs a body or the stored pick, and the week page's plan pick needs a route too.

**Why:** record 8 of Logging and monitoring already allows Apache to keep the query string; the app's own logs, spans and metrics are tested clean (`CookedPrivacyTests`).

**Undo:** moving the pick into a body later is a client and server change.

## 8. Whose meals does the "Last cooked" filter count?

**Decision:** everyone eating (Roel, 2026-12-23, from the autopilot question).

**Alternatives:**
- Everyone eating (chosen, recommended): follows Who's eating, like Suggested. With one other person picked, "Never" can show what they ate, so the text at the switch names the filter.
- Only my own meals: tells nothing about others, but can offer a recipe your partner had last week.
- No such filter: Suggested already puts recent meals at the bottom, and the rows stay used only to suggest.

**Why:** the same people as Suggested, for a meal you eat together.

**Undo:** easy, one query and two texts.

## 9. What is in sight at "Cooked" and "Remember what I ate"?

**Decision:** that it is kept for 12 months; the uses and what your groups see are behind the (i) (Roel, 2026-12-25, from the autopilot question).

**Alternatives**
- **"Kept for 12 months." (chosen):** one short line at each tap, the rest one tap away.
- Also name the groups, "Your groups see how often, without names": two lines at each tap on Cooked, but nobody has to tap to learn that others see something.

**Why:** Roel's pick. **Undo:** easy, two texts.
