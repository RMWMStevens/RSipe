# Food rules

Source: the features "Food rules per user", "Bug list 2026-12-13" and "Who's eating", 2026-12-10 to 2026-12-15, and "Variations applied by diet" (records 10 to 13), 2026-12-23 and 2026-12-24, "Highest spice level in the food rules" (records 14 to 17), 2026-12-25, and "More tags and filters" (records 18 to 20), 2026-12-23 and 2026-12-25. Only Roel's decisions are here.

## 1. What does a diet setting do in food rules?

**Decision:** a diet setting (none, vegetarian or vegan) on the food rules page, and a fitting variation is picked automatically. When the original breaks the diet or an allergen rule and a variation has the matching code (Vegan, Vegetarian, Gluten free, Dairy free), the page opens in it with the line "Shown as {name} for your food rules". The picker switches back, and a link that names a variation still wins (Roel, 2026-12-10).

**Alternatives**
- **Diet + pick a variation (chosen):** the page may open in a variation the cook did not pick; the line says so.
- Diet setting, warnings only: warns and filters like an avoid rule, but the page always opens at Original.
- No diet setting now: only ingredient and allergen rules. The diet setting comes later with swaps.

**Why:** recipes already know their diet from the catalogue. Vegetarian: meat and fish; vegan: also the rest. **Undo:** the pick: cheap, client only; the diet is stored.

## 2. What does a "dislike" rule do?

**Decision:** a quiet note. Both kinds of rule are stored. A disliked ingredient gets a quiet mark on the recipe page and in cooking mode ("You don't like mushrooms"), with no strike-through, and the filter ignores it. Ranking by dislikes comes with "Who's eating" (Roel, 2026-12-10, answer "Dislike").

**Alternatives**
- **A quiet note (chosen):** a dislike does not change the recipe list yet.
- Avoid only for now: only avoid rules; dislike is added when "Who's eating" can rank by it. No dislike rule until then.
- Same as avoid: one kind of rule; every rule warns, strikes through and counts for the filter. A dislike would look as strong as an allergy.

**Why:** ranking exists only once "Who's eating" suggestions are built (Could, Not started). **Undo:** ranking by dislikes comes with "Who's eating".

## 3. What happens with an ingredient that has no allergen or diet labels?

**Decision:** warn with "check", and keep the recipe in the filter. The recipe page and cooking mode show "Check {name}: no allergen labels yet". The "Fits my food rules" filter hides only known conflicts, and its help text says unlabelled ingredients are not checked (Roel, 2026-12-10, answer "No labels").

**Alternatives**
- **Warn "check", filter keeps it (chosen):** an unlabelled ingredient can stay in a filtered list.
- Warn "check", filter hides it: safer for allergies, but new recipes with a new ingredient drop out of the filtered list until someone labels it.
- Ignore unlabelled: only known labels count, no extra warning.

**Why:** a new ingredient typed in by a member has no labels until someone sets them. All 206 seed ingredients are labelled (81 with an allergen, 125 with none, none unknown, measured on a migrated database). **Undo:** cheap: one shared rule, and its copy in the server's swap check.

## 4. How do food rules show on the recipe list?

**Decision:** a recipe that breaks an avoid rule or the diet gets a small warning icon with text on its list card. A "Fits my food rules" switch in Filters hides those recipes. It is off at each start, like the other filters, and shows only when the member has an avoid rule (Roel, 2026-12-10, answer "List").

**Alternatives**
- **Mark + optional filter (chosen):** conflicting recipes stay visible unless the member turns the switch on.
- Filter only: no mark on the cards; the switch in Filters, off at each start. No warning on the cards.
- Filter on by default: for a member with rules, the list starts with the filter on, shown as a chip that can be removed. Conflicting recipes are out of sight until it is turned off.

**Why:** filters on the recipe list last for the app session only. **Undo:** cheap: the client only.

## 5. Are food rules per member or per group?

**Decision:** per member only. Group rules come with the Groups row (Roel, through the autopilot notes, 2026-12-10; alternatives from Roel, 2026-12-18).

**Alternatives**
- **Per member, groups later (chosen).**
- **Per member and per group now:** matches the plan row, but groups had to be built first.
- **Per group only:** one set per household, but no rule for one member alone, such as an allergy.

**Why:** no group exists in the code yet. **Undo:** group rules are planned with the Groups row.

**Replaced by** [record 5 of Groups](20261214-groups.md#5-what-are-a-groups-food-rules) (2026-12-14): a member's checks also use the rules of their default group.

## 6. What shows when the food rules fail to load?

**Decision:** designed first, not fixed in the maintenance pass: it is a row in the plan's Bugs and changes table, status Open (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Design it first (chosen):** decide where the notice with Try again shows (recipe page, cooking mode, shopping list), its text in both languages and its look.
- Fix it in the maintenance PR: a load-failed state in the store and one warning line with Try again on the recipe page and the cooking page, with the look left to Claude.

**Why:** when `GET /api/v1/me/food-rules` fails, every page acts as if the member has no rules, so a member who avoids milk sees butter with no warning. The fix adds a notice to several pages, so its look is a design question. **Undo:** cheap: nothing is built yet.

**Replaced by** [record 7](#7-where-does-the-notice-for-a-failed-food-rules-load-show-and-how) (2026-12-15): the notice is designed.

## 7. Where does the notice for a failed food rules load show, and how?

**Decision:** on the recipe page and in cooking mode, a `notice-warning` box with Try again where the food rule block sits, for every member whose load failed; it loads again when the connection comes back (Roel, 2026-12-15, from the autopilot question). Text in [Food rules](../features/food-rules.md#what-the-member-sees).

**Alternatives**
- **Box on the recipe page and in cooking mode (chosen):** those are the pages that warn.
- Also a line in the filters popover.
- One bar on every page, like the retry banner.

**Why:** the shopping list shows no food rule marks, so a failed load hides nothing there. **Undo:** easy.

**Replaces** [record 6](#6-what-shows-when-the-food-rules-fail-to-load).

## 8. What do suggestions do while ratings and eaten history don't exist?

**Decision:** dislikes now, the rest later: a sort keeps what fits everyone eating and puts the fewest disliked recipes first (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **Dislikes now (chosen, recommended):** the smallest build that works today.
- Also use recipe views in place of "last had": a view is not a meal.
- A top-5 suggestions row instead of a sort: more to build.
- Wait for the cooked history and ratings: nothing to use until both exist.

**Why:** it works with the data there is. **Undo:** easy: a sort can change or go.

**Replaced by** [record 5 of Cooked meals](20261222-cooked-meals.md#5-how-does-suggested-use-both) (2026-12-22), in part: ratings and the cooked history now rank suggestions too; fits-everyone and dislikes remain.

## 9. How do other people's dislikes count?

**Decision:** they rank recipes and are named, such as "mushrooms (Anna)" (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **Rank and name them (chosen):** more useful at the table, less private.
- Rank only, never shown (recommended): private, but the order looks arbitrary.
- Only my own dislikes: nothing of others is shared.

**Why:** the cook knows who does not like what. Sharing follows the same switch as avoid rules. **Undo:** easy in code, but what was shown has been seen.

## 10. How much must another member's variation fix before it opens by itself?

**Decision:** the same as the author's: its code matches your rules and it leaves fewer avoided ingredients than the original (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **Same as the author's (chosen):** one rule for all, but a partly fitting one can open; what is left stays marked or is swapped.
- Only a full fit, nothing avoided left: safer for allergies, but a partly fitting one stays closed, and one who avoids gluten and milk rarely gets one.

**Why:** one rule, and the marks stay on what is left. **Undo:** easy, client only.

**Replaces** [record 5 of Variations](20261209-variations.md#5-what-do-contributed-variations-build-now), [record 2 of Swaps](20261215-swaps.md#2-how-do-automatic-swaps-meet-variations) and [record 11 of Shopping list](20261210-shopping-list.md#11-what-does-the-list-use-for-a-recipe-added-from-the-week-plan-which-has-no-variation), in part.

## 11. Which one opens when you added one yourself?

**Decision:** yours, before better rated ones of others; the author's still goes before both (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **Mine first (chosen):** you made it because you cook it that way; one extra rule.
- Always the best rated: the same for everyone, but you pick your own by hand at each visit.

**Why:** you cook it that way. **Undo:** easy, client only.

## 12. Do the list's mark and filter count a fitting variation?

**Decision:** not in this build: a row of its own in the plan (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **Later (chosen):** this build stays small; until then the list warns too often, never too little.
- In this build: the server reads the variations of each recipe that breaks a rule on every list call; effect on speed not measured.
- Leave it as it is: the list keeps judging the recipe as written.

**Why:** a small build first. **Undo:** not applicable.

**Replaced by** [record 13](#13-do-the-lists-mark-and-filter-count-a-fitting-variation) (2026-12-24): both count it.

## 13. Do the list's mark and filter count a fitting variation?

**Decision:** yes, both also look at the variation that opens by itself, the author's or a member's (Roel, 2026-12-24, from a plan row handed to the build; alternatives from the autopilot question of 2026-12-23).

**Alternatives**
- **Count it (chosen):** the card says what the page opens; the server reads variations on a list call.
- Leave it as it is: the list keeps judging the recipe as written, and warns too often.

**Why:** a recipe that opens in a fitting variation should not be marked or hidden. **Undo:** easy, no stored data.

**Replaces** [record 12](#12-do-the-lists-mark-and-filter-count-a-fitting-variation).

## 14. What happens with a recipe without a spice level?

**Decision:** nothing is said: only recipes with a level count against the spice limit (Roel, 2026-12-25, from the autopilot question).

**Alternatives**
- **Say nothing (chosen):** the smallest build, but a hot curry without a level gives no warning.
- Say "check" on the recipe page when it has a hot ingredient (the advice): the card, the filter and "Suggested" leave it alone.
- Count it as too spicy when it has a hot ingredient: safer, but a stew with a pinch of chilli flakes goes too.

**Why:** not given. **Undo:** easy, app code only.

## 15. What does the warning on a recipe that is too spicy say?

**Decision:** who it is too spicy for and which ingredients make it hot, with "Use less, or leave them out" (Roel, 2026-12-25, from the autopilot question).

**Alternatives**
- **Name what is hot (chosen, the advice):** you see how to make it milder.
- Only say it is too spicy: shortest, but you look for the hot ingredients yourself.
- Strike the hot ingredients through: clearest, but less is often enough, and it looks as serious as an allergy.

**Why:** not given. **Undo:** easy, app code only.

## 16. What does the card say when a recipe is only too spicy?

**Decision:** "Too spicy" ("Te pittig"); with another broken rule it says "Breaks your food rules" (Roel, 2026-12-25, from the autopilot question).

**Alternatives**
- **"Too spicy" (chosen, the advice):** you see why without opening the recipe.
- "Breaks your food rules": the same words as for every rule, but you open the recipe to see it is only the spice.

**Why:** not given. **Undo:** easy, app code only.

## 17. Which spice level counts for a variation?

**Decision:** the recipe's level, with a note at a variation marked Spicy (Roel, 2026-12-25, from the autopilot question).

**Alternatives**
- **The recipe's level with a note (chosen, the advice):** a milder variation keeps the warning, too careful rather than too little.
- A level per variation: most exact, but a new field for everyone who writes one.
- The recipe's level without a note: a Spicy variation of a mild recipe gives no warning.

**Why:** not given. **Undo:** easy, no stored data.

## 18. Where do you say what a guest without an account can't eat?

**Decision:** in the recipe filters, which go along to the recipe and the meal as chips with a cross (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **The filters go along (chosen):** nothing to clean up, but a filter you set for yourself also counts until you remove it.
- A "Guests" part in "Who's eating" (the advice): every check follows it, but you must remove the guest afterwards.

**Why:** not given. **Undo:** medium, a meal keeps the rules.

## 19. Is a spice limit in the food rules part of More tags and filters?

**Decision:** no, later as a feature of its own (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **Later, on its own (chosen, the advice):** first only the filter. The rule also touches groups, sharing and every warning.
- In this feature: more work and a longer wait.

**Why:** not given. **Undo:** none, it is built: [Highest spice level](../features/highest-spice-level.md).

## 20. What does the shopping list remember of the filters?

**Decision:** the filter's rules with that recipe, on the device only (Roel, 2026-12-25, from the autopilot question).

**Alternatives**
- **Keep the rules (chosen, the advice):** swaps still work days later, but a diet or allergen, maybe a guest's health data, sits in device storage, without a name, until the recipe goes or you sign out.
- Memory only, with a warning: nothing stored, but the swaps are usually gone by the time you shop.
- No swaps on the list for a filter: most private, only a planned meal swaps.

**Why:** not given. **Undo:** easy, one key on the device.
