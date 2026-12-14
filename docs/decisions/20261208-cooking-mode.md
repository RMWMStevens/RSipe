# Cooking mode

Source: the features "Cooking mode" and "Cooking mode: full screen and swipe anywhere", 2026-12-08 to 2026-12-13. Only Roel's decisions are here.

## 1. What does cooking mode do about allergy warnings?

**Decision:** leave it to the two features that make warnings. Cooking mode shows none itself. The plan rows "Food rules per user and group" and "Allergen and diet icons" now say so (Roel, 2026-12-08).

**Alternatives**
- **Leave to those features (chosen):** no warnings here, no API change.
- Show allergens now: "Contains: milk, peanuts" on the recipe page and every cooking-mode screen, from each ingredient's allergen flags. The seed list's labels were not checked yet.
- Wait for warnings: hold cooking mode until one of those features has built them.

**Why:** at that time the app showed no allergy warning anywhere, and the recipe API sent no allergens. The food rules feature later built warnings (records [1](20261210-food-rules.md#1-what-does-a-diet-setting-do-in-food-rules) to [4](20261210-food-rules.md#4-how-do-food-rules-show-on-the-recipe-list)). **Undo:** the other features add the warnings.

## 2. Can a cook tick off a step in cooking mode?

**Decision:** no step ticks for now. Only the place is kept (you are on step 5); ingredients still get ticks. Kept as a later improvement, with room left for it in the design (Roel, 2026-12-08): "Don't go with ticks for now, but keep it open as a future improvement".

**Alternatives**
- **No step ticks (chosen):** simplest, but the plan asked for steps to tick off.
- Own checkbox: a big "Step done" checkbox on each step screen, apart from Next. Moving on doesn't tick, so a step that still runs (rice on its timer) stays open. Two taps to tick and move on.
- Done ticks and moves on: one big "Done, next" button ticks the step and opens the next. One tap per step, but easy to tick a step that still runs.

**Why:** Roel's call. **Undo:** cheap; kept open as a future improvement.

## 3. Does cooking mode keep the screen on, and for how long?

**Decision:** the screen is held on while cooking mode is open. It is let go after 30 minutes without a touch, unless a running timer that ends within the hour needs it. The next touch takes it again (Roel, 2026-12-08).

**Alternatives**
- **Off after 30 min idle (chosen):** a cook who walks away does not drain the battery all day.
- Always while open: simplest. A phone left on the counter stays lit until cooking mode is closed or the battery runs out.
- Only with a timer: the screen stays on only while a timer runs. Does not meet the plan's "screen kept on".

**Why:** the recommended option, chosen by Roel. **Undo:** not recorded. Caveat: not proven on an iPhone (check 6 in the Apple device checks).

## 4. Is the cooking mode mockup the design to build?

**Decision:** yes, as drawn, but with the step tick removed from the step screens and the tick icons in the steps overview changed to step numbers (Roel, 2026-12-08).

**Alternatives**
- **Approved as drawn (chosen):** build it this way. Small layout calls are made in the build and logged in the note. The drawn step tick had to go, to match [record 2](#2-can-a-cook-tick-off-a-step-in-cooking-mode).
- Comments on the mockup: Roel comments first, the design waits and the mockup changes. Slower.
- Build, steer on the PR: build now; Roel looks at the PR's screenshots and steers there. Changes come after the build.

**Why:** the mockup shows five screens ("Start cooking" button, ingredients with checkboxes, a step in large text with its timer, a ticked step, the steps overview with "Finish cooking"). **Undo:** not recorded.

## 5. How does a cook move between steps by touch?

**Decision:** swipe left for Next, swipe right for Back, anywhere on the cooking screen. The steps overview ignores swipes. While the page is zoomed in by pinching, a sideways drag is not a swipe, so the cook can still pan along the text (Roel, 2026-12-08).

**Alternatives:** not recorded, to fill in with Roel.
- Dropped: a style rule that blocks panning, because it blocked panning along zoomed text.

**Why:** not recorded. **Undo:** not recorded.

## 6. How does a first-time cook learn about the swipe?

**Decision:** small arrows that pulse, not a text popup. They show each time cooking mode opens (3 pulses in the first 3 seconds, within the 5 seconds of WCAG 2.2.2). A screen reader gets the same sentence as hidden text. No arrows on a device with a mouse, because a mouse cannot swipe (Roel, 2026-12-08).

**Alternatives**
- **Pulsing arrows (chosen):** one glance, no reading with messy hands, no tap, no space. A first-time cook may not read a pulsing arrow as "swipe".
- Text popup: a sentence that says swipe. Better for a first-time cook, but it would cover the step or need a dismiss.

**Why:** the arrows cost nothing, and a cook who forgot the swipe sees them again (R15). **Undo:** not recorded.

## 7. What does the button that opens cooking mode say?

**Decision:** "Start" (Dutch "Start") for every recipe, in place of "Start cooking" (Roel, 2026-12-11, from his bug row).

**Alternatives**
- **"Start" for every recipe (chosen):** one short word that fits a cake as well as a stew.
- A text per recipe type, such as "Start baking" for a baking recipe: fits better, but needs a text for each type and a rule for recipes with several types.

**Why:** "Start cooking" makes no sense for a baking recipe. **Undo:** a text change.

## 8. Where does a swipe turn the page in cooking mode?

**Decision:** anywhere on the page, edge to edge: every spot between the app's top bar and the timers bar, below, beside and on the buttons, and the side strips on a phone held sideways (Roel, 2026-12-13, from the autopilot question).

**Alternatives**
- **The page, edge to edge (chosen):** a change of the layout only. The top bar and the timers bar keep their own taps and scrolling.
- The whole screen, with the top bar and the timers bar too: needs a listener on the whole page in the app's script, and a sideways drag over a timer row would turn the page.

**Why:** the recommended option; it fixes the dead area below the buttons without new script. **Undo:** cheap: a style change.

## 9. Does cooking mode keep the app's top bar?

**Decision:** yes, the top bar with the theme, RSipe, the shopping list and the account stays (Roel, 2026-12-13, from the autopilot question).

**Alternatives**
- **Keep it (chosen):** theme and shopping list stay one tap away.
- Hide it in cooking mode: about 53 px more room for the step text, but the theme and the shopping list are out of reach until cooking mode closes.

**Why:** the recommended option; the wish was only about the gap at the bottom of the screen. **Undo:** cheap: a style change.

## 10. What does the phone's Back button do in cooking mode?

**Decision:** Back returns to the recipe page. "Start cooking" adds a history entry that Close removes again, so the recipe page is in the history once (Roel, 2026-12-08, from a note line).

**Alternatives**
- **Back to the recipe page (chosen):** needs a small script call (`history.back()`) and tracking for a restored tab. After a page reload, Close leaves the recipe page twice in the history (one extra Back press). Accepted.
- Back to the page before the recipe page (as first built): "Start cooking" replaces the address, so the recipe page is in the history once. Simpler, but Back skips the recipe page.

**Why:** Roel chose it over the build's own choice (replace the address). **Undo:** not recorded.
