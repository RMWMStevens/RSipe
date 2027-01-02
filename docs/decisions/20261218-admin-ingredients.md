# Admin ingredients

Source: the feature "Admin page for ingredients" (records 1 to 10) and "Ingredients page: Remove button on the far right" (records 11 to 13), on 2026-12-18, "Bug list docs review 2026-12-22" (record 16) and "Accessibility fixes" (record 17), on 2026-12-22, and "Recipe clean-up" (records 18 to 20), on 2027-01-02. Only Roel's decisions are here.

## 1. What does the admin page do with an ingredient that recipes use?

**Decision:** the admin can remove it, and the recipes that use it get another ingredient instead (Roel, 2026-12-18, from the request).

**Alternatives**
- **Remove with a replacement (chosen):** every use moves to the ingredient the admin picks.
- Refuse to remove an ingredient in use: the catalogue keeps its typos.

**Why:** no reason given beyond cleaning the catalogue. **Undo:** medium, a removed row is not brought back.

## 2. Which things can the admin change?

**Decision:** names and plurals in both languages, the diet and the allergens. Setting both labels marks the ingredient checked (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **Names, plurals, diet, allergens (chosen):** also the capitals of a name and a name in the other language.
- Every column of the row: also supermarket section, staple, days fresh.
- Names only.

**Why:** the labels are what makes an ingredient usable in rules and swaps. **Undo:** cheap, the page and API only.

## 3. How does a recipe's author hear about a replacement?

**Decision:** the admin replaces at once. The author sees "X was replaced by Y" once on the recipe and can change it (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **Replace at once, tell the author once (chosen):** no recipe is left with a removed ingredient.
- The admin suggests and the author picks (recommended by Claude): the row stays until every author answers.
- The author picks with no suggestion.

**Why:** no reason given. **Undo:** medium, the note and its table are built.

## 4. What happens to the recipes of a member who left?

**Decision:** the admin's replacement applies to them as well, with no note (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **The replacement applies (chosen, recommended):** the row can be removed.
- They keep the old ingredient: the row never goes.
- The admin may edit those recipes.

**Why:** nobody is left to answer a note. **Undo:** cheap.

## 5. What happens to food rules that name a removed ingredient?

**Decision:** they move to the replacement. A rule already on it stays (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **Move to the replacement (chosen, recommended):** also the rules of groups and the frozen-meal ticks.
- A replacement is required whenever rules exist.
- Delete the rules: risky for an allergy.

**Why:** an avoided allergen must not silently stop being avoided. **Undo:** cheap.

## 6. What happens to a step that names the old word?

**Decision:** the word is rewritten in every step, for a spelling fix and for a replacement (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **Rewrite the word in every step (chosen):** the coverage check keeps passing.
- Keep the old spelling as a hidden match word (recommended by Claude): the text keeps the typo.
- Leave it to the author: their next save is blocked.

**Why:** no reason given. **Undo:** medium, a rewrite cannot be taken back per recipe.

## 7. Which ingredients does the page list?

**Decision:** all of them, the unchecked ones first, with a search box and the number of recipes that use each (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **All, unchecked first (chosen, recommended).**
- Only the ingredients members added.

**Why:** the admin can also fix a checked one. **Undo:** cheap, client only.

## 8. How is the look of the page settled?

**Decision:** four mockups first, then built as shown (Roel, 2026-12-18, from the autopilot questions).

**Alternatives**
- **Mockups of the phone screens first (chosen):** list, edit, remove and the author's note.
- Reuse the look of the swaps page (recommended by Claude).
- After the mockups: change them first.

**Why:** no reason given. **Undo:** cheap, client only.

## 9. Are the admin's edits kept through the wipe before go-live?

**Decision:** no. The catalogue is cleaned up after go-live, and nothing is built for it now (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **Clean up after go-live (chosen, recommended).**
- A "Download as seed file" export later.
- The export in this feature.

**Why:** the database is emptied before go-live. **Undo:** cheap.

## 10. What if a member types a name that was removed?

**Decision:** the line uses the replacement, so the typo does not come back (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **Use the replacement (chosen, recommended):** also for a recipe form that still holds the removed id.
- Make a new ingredient again.

**Why:** no reason given. **Undo:** cheap.

## 11. Where do the buttons of the ingredient forms sit?

**Decision:** Close and Remove at the left, Save at the right end, in one row, also on a phone; the add form is Close, Save; the remove question keeps its order (Roel, 2026-12-18, from the autopilot questions).

**Alternatives**
- **Same row on a phone (chosen):** Save stays at the right end when it wraps.
- Phone keeps Remove on its own line.
- Remove kept at the right when the row wraps.
- **Add form follows, remove question keeps its order (chosen, recommended).**
- Add form and remove question follow the order.
- Edit form only.

**Why:** Save is in one place on the page. **Undo:** easy: the markup order and one CSS class.

## 12. What does the ingredient form's Remove button say?

**Decision:** "Remove" / "Verwijder", without the three dots (Roel, 2026-12-18, from a change request on the PR).

**Alternatives**
- **No dots, the shorter Dutch word (chosen):** "Verwijder" fits the row at 360 px; the action is the button inside the remove question.
- Keep "Remove…" / "Verwijderen…": the dots say a next step opens.

**Why:** the shorter label fits. **Undo:** easy: four resource values.

## 13. What is the screen reader name of the ingredient form's Remove button?

**Decision:** "Remove {0}" / "Verwijder {0}", its own key `RemoveFormNamed`; the button in the remove question keeps `RemoveNamed`, "{0} verwijderen" (Roel, 2026-12-18, from a second change request on the PR).

**Alternatives**
- **Own name that starts with the visible word (chosen):** voice control that says the visible word finds the button (WCAG 2.5.3, label in name).
- Keep one name, "{0} verwijderen", for both buttons: in Dutch the visible "Verwijder" is only a word start of it.

**Why:** the name holds the visible word at its start in both languages. **Undo:** easy: one markup attribute and two resource values.

## 14. What happens when someone else removed the ingredient?

**Decision:** the page loads the list again and says "This ingredient is not there any more" above the list, if that stays small (Roel, 2026-12-19, in his own words: unlikely with one admin, fix it only if it adds little code).

**Alternatives**
- **Message on the page (chosen):** one flag, one callback from the row; the row's own message was never seen, because the reload removes the row.
- Leave it out: the row just disappears.

**Why:** the message was written but never shown. **Undo:** easy: client code only.

## 15. Where does the focus go on a phone after the admin's actions?

**Decision:** Edit goes to the edit form, Add ingredient to its heading, the form's Remove to "Keep it", a confirmed remove to the next row's Edit (else the row before, else the search field), a save that moves the row to that row's Edit, and OK on the replaced notice to the recipe title (Roel, 2026-12-19, from the autopilot question). The Swaps page follows it at both widths. The wide Ingredients page keeps its focus.

**Alternatives**
- **Focus lands on what took the pressed button's place (chosen).**
- The form's first field: opens the phone keyboard.
- The page title for all.

**Why:** the focus stays where the user was working. **Undo:** easy: client only.

## 16. What happens to a member's notes about replaced ingredients when they leave?

**Decision:** they are deleted with the rest (Roel, 2026-12-22, picked from the docs-against-code review's bugs).

**Alternatives**
- **Delete them (chosen):** leaving deletes everything that is only the member's.
- Keep them: they hold ingredient names and a member number, no name or address.

**Why:** nobody can read them any more. **Undo:** easy in code, but deleted notes do not come back.

## 17. Does the NEVO search say how many foods it found?

**Decision:** yes (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **One hidden line (chosen, recommended):** a screen reader hears the number; the screen shows the same as before.
- Leave it: a screen reader hears only "nothing found".

**Why:** the recipe search does the same. **Undo:** easy, one text.

## 18. Which unused ingredients does the app delete by itself?

**Decision:** only those under "Not checked" (Roel, 2027-01-02, from the autopilot question).

**Alternatives**
- **Only "Not checked" (chosen, recommended):** what members typed.
- Also those the admin checked: their labels are lost.

**Why:** Roel gave no reason. **Undo:** the code is easy; a deleted ingredient comes back only when someone types it again.

## 19. When are unused ingredients deleted?

**Decision:** within a day, in a daily clean-up (Roel, 2027-01-02, from the autopilot question).

**Alternatives**
- **A daily clean-up (chosen, recommended).**
- Right after the save: code in every place that changes or deletes a recipe.

**Why:** Roel gave no reason. **Undo:** easy.

## 20. Does the Ingredients page list the recipes that use an ingredient?

**Decision:** yes, each with a button to the recipe (Roel, 2027-01-02, from the autopilot question).

**Alternatives**
- **A list with a button per recipe (chosen, recommended).**
- Only the number.

**Why:** Roel gave no reason. **Undo:** easy.
