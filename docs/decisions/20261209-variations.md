# Variations

Source: the features "Variations" and "Contributed variations", 2026-12-09 to 2026-12-10, and "Recipe page: info icon, wide-screen steps, Add a variation, Make it popup width" (records 8 to 10), on 2026-12-19 and 2026-12-20, and "Security review fixes" (record 11), 2026-12-22, and "Variations applied by diet" (record 12), 2026-12-23. Only Roel's decisions are here.

## 1. What do the author's own variations cover?

**Decision:** as drawn: the author's own variations (Roel, 2026-12-09). Contributed ones came next (records [5](#5-what-do-contributed-variations-build-now) to [7](#7-is-a-variations-code-checked)).

**Alternatives**
- **As drawn (chosen, recommended):** replace, leave out and add ingredients, plus own or replacing steps; editor tabs with the coverage check per variation; the recipe page's pick, which cooking mode, print and timers follow.
- Ingredients first: smaller, but an added ingredient cannot pass the publish check until variation steps exist.
- Also contributed ones: any member adds a variation to someone else's recipe. Bigger: rights, credit, a notice when the author changes a line.

**Why:** the plan has separate rows for other members' variations and "make it vegan" swaps. **Undo:** variations are stored, so removal needs a migration.

## 2. How does a step read in a variation?

**Decision:** swap and drop; the swapped-in word gets its own colour (Roel, 2026-12-09, his own answer). The colour must meet WCAG 2.2 AA contrast and meaning must not rest on colour alone.

**Alternatives**
- **Swap and drop, with a colour (chosen, Roel's wording):** the new name goes in, a left-out name's words are removed. Sentences can break; the author fixes that by replacing the step.
- Swap and strike (the recommended option): the left-out name is struck through, with hidden text "left out".
- Text as written, plus a line: "In Vegan: tofu instead of chicken thigh, without fish sauce". The reader translates while cooking.

**Why:** Roel's own answer; the colour must meet WCAG 2.2 AA contrast and meaning must not rest on colour alone. **Undo:** cheap; display rules only.

## 3. Does the recipe page remember the picked variation?

**Decision:** approve as drawn: the pick starts at Original each time (Roel, 2026-12-09).

**Alternatives**
- **Approve as drawn (chosen, recommended):** like the servings, the pick is not remembered.
- Remember the pick per recipe on the device: fewer taps for a vegan household; one more stored value.
- I'll look first: hold the design until Roel has looked on his phone. Slower.

**Why:** simplest. **Undo:** cheap.

## 4. Which codes and icons do variations have?

**Decision:** Roel's four points (2026-12-09). (1) A code from a fixed list, with an icon (a leaf for vegan and vegetarian, a pepper for spicy). (2) Each code has a colour, never the colour alone, with contrast calculated in both themes. (3) A vegan or vegetarian original shows that icon on "Original". (4) A recipe with no variations shows no variation button. Alternatives from Roel, 2026-12-18.

**Alternatives**
- **Codes with icons and colours (chosen).**
- **A free name only:** the state before. The simplest, but no icon and no link to diets or food rules.
- **The author picks any icon:** more freedom, but the icon has no meaning the app can match to a diet.
- **Codes and icons, no colours:** no contrast work in two themes, but harder to spot.

**Why:** Roel's four points, as listed. **Undo:** mostly cheap; a new code goes at the end of the list.

## 5. What do contributed variations build now?

**Decision:** contribute now, auto-apply later (Roel, 2026-12-10).

**Alternatives**
- **Contribute now, auto-apply later (chosen, recommended):** any member adds a variation to another member's published recipe: live at once, credited "by {name}", managed by its creator and the admin. Auto-apply, best-rated order and swaps move to the Food rules and Swaps rows. Readers pick by hand for now.
- Also a small diet setting on the Account page (vegan, vegetarian, none): the Food rules row would build on a setting designed here.
- Wait for Food rules: later, but the whole row lands at once.

**Why:** the plan says "auto-applied for matching rules", but there is no base yet: no diet setting or food rules, no meal ratings, no catalogue swaps. **Undo:** stored variations need a migration to remove.

**Replaced by** [record 11](#11-may-an-author-remove-another-members-variation) (2026-12-22, in part): the recipe's author may also remove one.

**Replaced by** [record 10 of Food rules](20261210-food-rules.md#10-how-much-must-another-members-variation-fix-before-it-opens-by-itself) (2026-12-23, in part): a contributed variation that fits opens on its own now.

## 6. What happens when the author changes a recipe under a contributed variation?

**Decision:** hide it until fixed (Roel, 2026-12-10).

**Alternatives**
- **Hide it until fixed (chosen, recommended):** readers no longer see it. Its creator and the admin see "Needs an update"; the creator also sees a "Your variations" list on the Account page. A fixing save makes it live again. No mail. It can vanish from readers without notice.
- Keep it, with a warning: stays in the pick as "May be out of date"; readers may follow an outdated variation.
- Hide it and mail the creator: uses the Migadu budget of 20 mails a day for all domains, and login mail was not live then.

**Why:** the author may remove or change a line or step the variation uses; swaps and in-app notifications do not exist yet. **Undo:** cheap.

**Replaced by** [record 11](#11-may-an-author-remove-another-members-variation) (2026-12-22, in part): the recipe's author also sees it.

## 7. Is a variation's code checked?

**Decision:** warn, do not block (Roel, 2026-12-10).

**Alternatives**
- **Warn, don't block (chosen, recommended):** the editor names each ingredient that does not fit the code by the catalogue, or has no label yet; the save goes through. Spicy and Other are not checked. A wrong code can still be saved.
- Block the save: a new ingredient without labels blocks it until labelled.
- No check: nothing helps the creator.

**Why:** the code (Vegan, Vegetarian, Gluten free, Dairy free) is the creator's free choice, and auto-apply later trusts it; this covers the author's variations too. The check reads the catalogue's diet and, for Gluten free and Dairy free, the gluten and milk allergen tags. **Undo:** cheap.

## 8. Does "Add a variation" stay under the picker?

**Decision:** no, it moves to the "+" menu of the top row, only there; a recipe without variations shows no Variation block (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- **Only in the "+" menu (chosen):** the picker loses its add button; the row looks cleaner.
- In both places: the button stays under the picker too.

**Why:** one place for the action, and the picker shows only what there is to pick. **Undo:** easy, client only.

## 9. Who sees "Add a variation" in the "+" menu?

**Decision:** only members who are not the author (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- **Not the author (chosen):** the author adds variations in the editor.
- Also the author, opening the editor.

**Why:** the author's way in is the editor; the menu row is for readers. **Undo:** easy.

## 10. Does "Add your variation" become "Add a variation"?

**Decision:** yes, in English and Dutch: "Add a variation", "Voeg een variant toe" (Roel, 2026-12-19, his note).

**Alternatives**
- **Rename (chosen):** his wording, in both keys and both languages.
- Keep "Add your variation".

**Why:** his wording. **Undo:** easy, two strings.

## 11. May an author remove another member's variation?

**Decision:** yes, remove only (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Remove only (chosen):** the recipe's author takes it off the recipe, without editing it and with no message to its maker. The author also sees the ones that need an update.
- Keep it: only the maker and the admin remove it, so the author can't clear their own recipe's page.

**Why:** a variation shows on the author's recipe, and a hidden one still counts towards the limit of 10. **Undo:** easy, a code change; a removed variation is gone.

**Replaces** [record 5](#5-what-do-contributed-variations-build-now) and [record 6](#6-what-happens-when-the-author-changes-a-recipe-under-a-contributed-variation), in part.

## 12. In which order does the picker list the variations of other members?

**Decision:** best rated first, after the author's; no ratings counts as 3 stars (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **Best rated first (chosen):** the same order as the automatic choice, but no number shows why.
- Best rated with a star and the number: clearer, but a fuller picker, and a number often rests on one rating.
- Oldest first, as before: never changes order, a little more code.

**Why:** one order for both. **Undo:** easy, the server's sort.
