# Buttons and focus

Source: the features "Editor: step spacing, Delete in the top row, ingredient synonyms" (records 1 and 2), "Bug list 2026-12-17 (c)" (record 3), "Ingredients page: Remove button on the far right" (record 4), "Drop the dots from buttons that open a question" (record 5), "Bug list 2026-12-19" (records 6 and 7), "Vibe test 2: focus follow-up bundle" (records 8 to 10), "Seen nearby: PhotoField client markup" (record 11), "Maintenance 2026-12-22" (record 12) and "Accessibility fixes" (record 13), 2026-12-13 to 2026-12-22. Only Roel's decisions are here.

## 1. What does the Delete button in the top row look like?

**Decision:** a round bin icon button in the danger colour, read out as "Delete recipe" (Roel, 2026-12-13, from the autopilot question and his bug row of 13 Dec). It sits at the end of the top row of a saved recipe's first page, where Import sits on a new recipe.

**Alternatives**
- **A round bin icon button (chosen):** the Dutch title "Recept bewerken" stays on one line from 390 px; a bin is a known sign for delete.
- The word "Delete" / "Verwijderen" (recommended): the clearest, but "Recept bewerken" takes two lines at 360 to 412 px.
- "Delete" / "Wissen": the Dutch title is on one line only from 412 px.

**Why:** the title stays on one line on most phones. **Undo:** cheap, the app only.

**Replaced by** [record 24 of Wide layout](20261218-wide-layout.md#24-which-other-icon-buttons-get-words) (2027-01-02), in part: the editor's wide Delete recipe button shows its word; the phone keeps the bin.

## 2. Where does the question "Delete this recipe?" show?

**Decision:** in a dialog over the dimmed page, like Share (Roel, 2026-12-13, from the autopilot question).

**Alternatives**
- **A dialog over the dimmed page (chosen):** nothing on the page moves, and the focus stays inside the dialog until it is answered.
- The same red notice right under the top row (recommended): reuses the old code, but the form moves down.

**Why:** the question stands apart from the form. **Undo:** cheap, the app only.

## 3. Are there text links in the app?

**Decision:** no: an in-app move in or beside a sentence is a button (Roel, 2026-12-17, from a note line: "Don't use those at all anymore"; alternatives from Roel, 2026-12-18). Cards, back buttons, the name of a recipe or variation in a list, timer rows and outside links stay.

**Alternatives**
- **Buttons, some links stay (chosen):** a `GoButton`, 44 px, with the same address.
- **Links styled as buttons:** 44 px, and they keep the address, but they are still links, if links are what fails in the installed app.
- **Buttons everywhere:** one rule, but cards and names in lists lose what a link does.

**Why:** Roel says text links do not work in the installed app; the cause was not measured. **Undo:** easy: markup only.

## 4. What does the button that closes a form say?

**Decision:** the form and question buttons that said "Back" or "Cancel" say "Close" ("Sluiten"); `BackLink` at the top of a page keeps "Back" (Roel, 2026-12-18, from the autopilot question and a change request). Where a form has a Save, its row is Close at the left, Save at the right end; the questions and the stacked buttons of the contributed variation page keep their order.

**Alternatives**
- **"Close" on every button that closes a form or question (chosen):** "Back" only leaves the page.
- "Close" on the ingredients page only (recommended by Claude): the other forms keep "Back".
- Keep "Back" and "Cancel".
- "Cancel" on the ingredients page.

**Why:** one word for closing a form and leaving the page confused Roel. **Undo:** easy: two resource keys and the button order.

**Replaced by** [record 6](#6-what-does-the-safe-button-of-a-delete-or-remove-question-say) (2026-12-19), in part: delete and remove questions say "Keep it".

## 5. Do buttons that open a next step end in dots?

**Decision:** no. A button or link that only opens a next step (a question, a menu, a page that asks) says its word and nothing more: "Remove" / "Verwijder" on People, "Delete my account" / "Mijn account verwijderen", "Share" / "Delen" (Roel, 2026-12-18, from a consistency request). Follows [record 12 of Admin ingredients](20261218-admin-ingredients.md#12-what-does-the-ingredient-forms-remove-button-say) and [record 13](20261218-admin-ingredients.md#13-what-is-the-screen-reader-name-of-the-ingredient-forms-remove-button).

**Alternatives**
- **No dots on every such button (chosen):** one rule; the next step says what happens.
- Keep the dots everywhere except the ingredient form's Remove.

**Why:** consistency with the ingredient form. Status texts ("Loading…") keep their dots. **Undo:** easy: six resource values.

## 6. What does the safe button of a delete or remove question say?

**Decision:** "Keep it" ("Bewaren") on all 10 questions that delete or remove something; forms and other questions keep "Close" (Roel, 2026-12-19, from the autopilot question). The Share dialog's "Stop sharing" keeps "Close".

**Alternatives**
- **"Keep it" on every delete or remove question (chosen):** the word says what happens to the data.
- "Close" everywhere (recommended by Claude).
- Leave the 5 that had "Keep it".

**Why:** one word for one kind of question. **Undo:** easy: resource keys.

**Replaces** [record 4](#4-what-does-the-button-that-closes-a-form-say) in part.

## 7. Which way do buttons that are off during a call keep their focus?

**Decision:** all 53 buttons whose off state came from a busy flag get `aria-disabled="true"` and the same dimmed look; a press does nothing until the call ends (Roel, 2026-12-19, from the autopilot question). Buttons off for another reason stay `disabled`.

**Alternatives**
- **All of them, one way (chosen):** `disabled` drops the focus to the page.
- Only the buttons named in the bug list.
- Keep `disabled` and restore the focus after.

**Why:** one way everywhere. **Undo:** medium: 23 files.

## 8. Where does the focus go after "Send a new code"?

**Decision:** a send that starts the one-minute wait moves the focus to the code field; the button stays `disabled` while the wait runs (Roel, 2026-12-19, from the autopilot question). [Record 7](#7-which-way-do-buttons-that-are-off-during-a-call-keep-their-focus) holds for the button.

**Alternatives**
- **Focus the code field (chosen):** the new code is typed there.
- `aria-disabled` on the button during the wait: changes [record 7](#7-which-way-do-buttons-that-are-off-during-a-call-keep-their-focus), which keeps `disabled` for a button off for another reason.
- Leave the focus on the button.

**Why:** the new code is typed in the code field, and "too many tries" shows under it. **Undo:** easy, one line.

## 9. How do the Settings tick boxes and the time pick behave while their call runs?

**Decision:** they get `aria-disabled="true"` during their call, the same dimmed look, and a guard in `app.js`: a click or Space does nothing, and a pick on the select is put back (Roel, 2026-12-19, from the autopilot question).

**Alternatives**
- **`aria-disabled` with the guard (chosen):** one way for every control, and the focus stays.
- Keep `disabled` and give the focus back after the call.
- Leave them as they were.

**Why:** one way for every control that is off during its call. **Undo:** easy, client only.

## 10. Are the Share dialog's author switch and the photo field's file input fixed too?

**Decision:** no, they stay out of this bundle; the UI text test leaves out those two matches (Roel, 2026-12-19, from the autopilot question).

**Alternatives**
- **Keep to the four items (chosen):** the bundle's scope stays fixed.
- Include both.
- The Share dialog's switch only.

**Why:** the same busy `disabled` flaw is real there, but the bundle was scoped to four items. **Undo:** easy, a later fix.

**Replaced by** [record 11](#11-is-the-photo-fields-focus-fixed-too-also-after-a-pick-and-a-remove) (2026-12-21), in part: the photo field is fixed. The Share dialog's switch was fixed on 2026-12-21 as well (PR 167).

## 11. Is the photo field's focus fixed too, also after a pick and a remove?

**Decision:** yes, in one PR (Roel, 2026-12-21, from the autopilot question). A field that is off keeps the focus (`aria-disabled`), the first pick moves it to "Change photo", a remove to the "Add photo" tile.

**Alternatives**
- **Fix both extra cases too (chosen, recommended by Claude):** a few lines, the way the Import page does it.
- **Only the listed items:** the two cases stay on the list of things seen for later.

**Why:** the same lost focus on the same control. **Undo:** easy, client only.

**Replaces** [record 10](#10-are-the-share-dialogs-author-switch-and-the-photo-fields-file-input-fixed-too) for the photo field.

## 12. Is the lost focus on editor pages 2 and 3 fixed now?

**Decision:** yes, in this PR (Roel, 2026-12-22, from the autopilot question): pages 2 and 3 lose the keyboard focus after most actions, so each action puts it on a next button or field ([Recipe editor](../features/recipe-editor.md#keyboard-focus)). The − and + buttons at their limit keep [record 7](#7-which-way-do-buttons-that-are-off-during-a-call-keep-their-focus).

**Alternatives**
- **Fix it in this PR (chosen):** follows the step cards and the swaps page.
- Design it first: a focus map to agree on before the build.

**Why:** a keyboard or screen reader user starts at the top again after nearly every action. **Undo:** easy, client only.

## 13. Do the ingredient suggestions close when you leave the field?

**Decision:** yes, with the Tab key only (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Close on Tab (chosen, recommended):** a mouse click works as before.
- Leave them open: a keyboard user goes on with the list open above the next field.

**Why:** closing on a mouse press would move the buttons under it. **Undo:** easy, one line per field.
