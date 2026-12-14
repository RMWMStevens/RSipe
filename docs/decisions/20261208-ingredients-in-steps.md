# Ingredients in steps

Source: the feature "Editor: step spacing, Delete in the top row, ingredient synonyms", 2026-12-08 to 2026-12-13. Only Roel's decisions are here.

## 1. Does the coverage check cover variations now?

**Decision:** build the check for the base recipe now; the per-variation rules become requirements of the variations feature (Roel, 2026-12-08). Variations were built later (records [1](20261209-variations.md#1-what-do-the-authors-own-variations-cover) to [4](20261209-variations.md#4-which-codes-and-icons-do-variations-have)).

**Alternatives**
- **Base check now (chosen, recommended):** the variations feature adds a tab per variation, replacements covered where the original is named, a step for each added ingredient, removed ones hidden.
- Wait for variations: build both together. Slower.
- Variation logic now, unused: code with no user until variations exist.

**Why:** no variation code existed yet. **Undo:** cheap.

## 2. How does a tapped ingredient sit in a step?

**Decision:** as its plain name, found again by matching names (Roel, 2026-12-08).

**Alternatives**
- **Plain name, matched (chosen, recommended):** tapping "ui" types "ui". A step uses every ingredient whose name appears as a whole word.
- Bracketed link, stored: types "[ui]", a stored link that follows a rename. Needs a stable id per line.
- Chip inside the text: needs a custom text editor, which often misbehaves with Android keyboards.

**Why:** simplest; amounts, swaps and warnings later find the same words. **Undo:** mostly cheap; a stored link could be added with a migration.

**Replaced by** [record 6](#6-what-happens-to-the-pinned-ingredient-bar) (2026-12-12): the tap is gone: a plain list of the missing ingredients replaces the bar.

**Replaced by** [record 9](#9-which-shorter-words-count-as-naming-an-ingredient-in-a-step) (2026-12-13): a list of short words also counts, so "de kip" counts for "kippendijen".

## 3. Where do steps show their amounts?

**Decision:** recipe page, print and cooking mode (Roel, 2026-12-09). The editor and the "All steps" rows stay plain.

**Alternatives**
- **Recipe page, print and cooking mode (chosen, recommended):** print comes free, as the page and print share one list.
- Cooking mode only: less on the page, but amounts show only at the stove.
- Recipe page and cooking mode, not print: one more rule to keep.

**Why:** a cook reads steps in all three places. **Undo:** cheap; nothing is stored.

## 4. Which steps show an ingredient's amount when several name it?

**Decision:** only the first step that names it (Roel, 2026-12-09). This was not the recommended option.

**Alternatives**
- **Only the first step (chosen):** no repeated amounts. A later step shows none, even when it uses the ingredient.
- Every step that names it (the recommended option): "half the butter (100 g)" shows the whole amount, so a partial use can be misread.

**Why:** a partial use later in the recipe is never misread. **Undo:** cheap.

## 5. What do two lines of one ingredient show?

**Decision:** each line's amount, joined by a plus sign (Roel, 2026-12-09).

**Alternatives**
- **Each amount, joined by + (chosen, recommended):** "knoflook (2 + 1 tenen)". A little longer.
- The total when the units match: "knoflook (3 tenen)"; wrong when a step uses one portion.
- No amount for such an ingredient: less help for the cook.

**Why:** matching by name cannot tell which line a step means (2 cloves for the marinade, 1 for the sauce). **Undo:** cheap.

## 6. What happens to the pinned ingredient bar?

**Decision:** the bar goes. A plain list of the missing ingredients sits above the buttons, with no tap to put a name in a step (Roel, 2026-12-12, from the autopilot question).

**Alternatives**
- **Remove the bar; plain list, no tap (chosen):** the list only names what is missing, so authors type each name themselves.
- Remove the bar; the list has chips, and a tap types the name into a step (recommended): faster to fix, but a row of buttons.
- Keep a slim bar at the top with only the missing chips, as well as the list at the bottom: two places that say the same.

**Why:** one calm place at the bottom. Roel's partner asked what she did wrong when she saw the red count. **Undo:** medium: the bar and the tap script are in git history ([#30 (Ingredient coverage check in the recipe editor)](https://github.com/RMWMStevens/RSipe/pull/30)).

**Replaces** [record 2](#2-how-does-a-tapped-ingredient-sit-in-a-step).

## 7. Can a draft still be saved with ingredients missing?

**Decision:** yes. Publish on a draft and Save on a published recipe stay refused, and "Save as draft" and "Next" still save (Roel, 2026-12-12, from the autopilot question). The line under the list names the refused button.

**Alternatives**
- **Drafts save; the line names the refused button (chosen, recommended):** a half-written recipe is never lost.
- Block "Save as draft" on the Steps page too: only in the app, because the server cannot tell "Save as draft" from "Next".

**Why:** a recipe in progress should never be lost. **Undo:** cheap.

## 8. What does the list show when a recipe has variations?

**Decision:** the missing ingredients of the open tab, and one button for each other tab that still misses some; the button opens that tab (Roel, 2026-12-12, from the autopilot question).

**Alternatives**
- **The open tab's list plus a button per other tab that misses (chosen, recommended):** the area always says what holds back Publish or Save, because there is one button for all tabs.
- Only the open tab's list: a complete tab shows nothing while the button is still refused.

**Why:** Publish and Save are one button under all tabs. **Undo:** cheap.

## 9. Which shorter words count as naming an ingredient in a step?

**Decision:** a list of short words for each catalogue ingredient, written by Claude and checked by Roel after the merge (Roel, 2026-12-13, from the autopilot question and his bug row of 10 Dec).

**Alternatives**
- **A list of short words per ingredient (chosen, recommended):** "kaas" counts for geraspte kaas, not for pindakaas. Needs a new column and a migration.
- The last word of a name of several words, plus a list for Dutch compounds: less to check, but wrong words count ("clove" for garlic clove, "butter" for peanut butter).
- The last word only: no list, but "boter" still does not count for roomboter.

**Why:** the catalogue's names follow no single pattern: compounds such as pindakaas are not kaas, and English "garlic clove" needs its first word. **Undo:** cheap for the matching; the column stays.

**Replaces** [record 2](#2-how-does-a-tapped-ingredient-sit-in-a-step).
