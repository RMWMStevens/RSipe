# Navigation and the recipe page top row

Source: the features "Navigation: back button everywhere", "Editor top row: Import beside the title", "Editor: step spacing, Delete in the top row, ingredient synonyms", "Bug list 2026-12-13", "Bug list 2026-12-14", "Seen nearby: UI and accessibility", "Seen nearby: client and app code tidy", "Bug list 2026-12-17", "Recipe page: Make it button and plus menu" (record 18), "Bug list 2026-12-17 (c)" (records 19 and 20), "Find buttons side by side and Back on every back button" (record 21), "Ingredients page: Remove button on the far right" (record 24) and "Drop the dots from buttons that open a question" (record 25), "Bug list 2026-12-19" (records 29 and 30) and "Vibe test 2: focus follow-up bundle" (records 31 to 33), 2026-12-10 to 2026-12-19. Only Roel's decisions are here.

## 1. What does the top bar do when tapped?

**Decision:** "RSipe" in the top bar opens the start screen from every page (Roel, 2026-12-10, asked again 2026-12-11).

**Alternatives**
- **The logo "RSipe" as a link (chosen):** one tap home from anywhere.
- Nothing (as built).
- The whole bar as a link: the bar also holds the theme, shopping list and account buttons, which need their own taps.

**Why:** one tap home from anywhere, without taking the other buttons' taps. **Undo:** cheap, the app only.

## 2. How does someone go back?

**Decision:** a back button on every page that goes back (Roel, 2026-12-11).

**Alternatives**
- **A back button everywhere (chosen):** "Cancel" and "Back" stop being plain text.
- Plain text links (as built): "Cancel" and "Back" as underlined text, and an underlined "‹ Recipes" on other pages.

**Why:** Roel's choice; a button is easier to see and tap. **Undo:** cheap, the app only.

## 3. Where does the page title go?

**Decision:** in the same row as the back button, on every page whose title sits right under it; the recipe page and cooking mode keep their title lower down (Roel, 2026-12-11 for New recipe, 2026-12-12 for the other pages).

**Alternatives**
- **Every such page (chosen, recommended):** the editor's three pages, Your account, Food rules, People, About, Shopping list, Import, a contributed variation, Delete account, Start times and Not found.
- Only the editor's three pages: the other pages keep the title on its own row.
- Only New recipe page 1: every other page keeps the title on its own row.

**Why:** it saves a row on every page, and every page looks the same. **Undo:** cheap, the app only.

**Replaced by** [record 7](#7-where-does-the-page-title-sit-in-the-top-row) (2026-12-12): the title sits in the middle of the row, not at its left.

## 4. Where does "Loading…" show?

**Decision:** in the middle of the free space under the page's top row, on every page that shows it (Roel, 2026-12-11 for the wish, 2026-12-12 for the place).

**Alternatives**
- **The middle of the free space (chosen, recommended):** left to right and top to bottom, near where "Preparing…" shows when the app starts.
- Centred left to right only, just under the top row: nothing moves far when the page fills in.
- At the top left (as built).

**Why:** it reads as the page loading, like "Preparing…" when the app starts. **Undo:** cheap, the app only.

**Replaced by** [record 1 of Loading](20261215-loading.md#1-what-does-a-waiting-page-show) (2026-12-15): grey shapes in the page, not a text.

## 5. What does the back button look like?

**Decision:** a rounded button with a chevron and a word, such as "‹ Recipes" or "‹ Back" (Roel, 2026-12-12). The words are short: see [record 6](#6-which-words-go-on-the-back-buttons).

**Alternatives**
- **A button with a chevron and a word (chosen):** the word says where the button goes. On a small phone it is too wide for some title and page count together, so the page count wraps to the next line first.
- A round button with only a chevron, the same kind as Share and Print (recommended): small enough to put the title beside it. A screen reader says where it goes.

**Why:** the word says where the button goes, also for a first-time user. **Undo:** cheap, the app only.

**Replaced by** [record 8](#8-where-does-the-editors-page-count-go) (2026-12-12): the page count no longer sits in the row.

## 6. Which words go on the back buttons?

**Decision:** the shorter word wherever it is still true (Roel, 2026-12-12).

**Alternatives**
- **Short words (chosen):** "Back" on editor page 1, "Account" on Food rules, People and About, "New" on Import, Dutch "Wijzig" for Edit; Delete account keeps "Cancel", which says what happens. More room on a small phone, but page 1's "Back" still drops what was typed, as "Cancel" said; at 360 px in Dutch, Edit still wraps by half a pixel (measured 2026-12-12).
- The longer words as built ("Cancel", "Your account", "New recipe", "Bewerken"): a little clearer, but wider.

**Why:** Roel prefers short button labels in English and Dutch. **Undo:** cheap, the app only.

**Replaced by** [record 11](#11-how-does-the-recipe-pages-top-row-fit-the-pin-button) (2026-12-13): the Edit button says "Edit" ("Bewerken") instead of "Wijzig".

**Replaced by** [record 21](#21-what-do-the-back-buttons-say) (2026-12-17): every back button says "Back".

## 7. Where does the page title sit in the top row?

**Decision:** in the middle of the page, on every page with a back button and a title in its top row (Roel, 2026-12-12, from the autopilot question).

**Alternatives**
- **Centred on every such page (chosen, recommended):** the title's text is centred between two equal sides, so a button at the end keeps it in the middle. How a title too wide for those sides sits is in [Navigation](../features/navigation.md#the-back-button).
- Centred on the editor's pages only: the other pages keep the title left, so the pages differ.
- Left, beside the back button (as built): it takes the free space and does not look centred.

**Why:** the title looks centred, and every page keeps the same row ([record 3](#3-where-does-the-page-title-go)). **Undo:** cheap, the app only.

**Replaces** [record 3](#3-where-does-the-page-title-go).

## 8. Where does the editor's page count go?

**Decision:** above the bottom button, on all three editor pages: above Next on pages 1 and 2, above Publish or Save on page 3 (Roel, 2026-12-12, from the autopilot question).

**Alternatives**
- **Above the bottom button on every page (chosen):** the top row is the same on every page and the count still shows on all three.
- Only on the pages without Import, at the end of the top row (recommended): the count stays where it was, but the rows of page 1 and pages 2 and 3 differ.
- No count at all: the shortest, but a member no longer sees how far the editor goes.

**Why:** the top row stays the same on every page. **Undo:** cheap, the app only.

**Replaces** [record 5](#5-what-does-the-back-button-look-like).

## 9. What does the Delete button in the top row look like?

**Decision:** a round bin icon button in the danger colour, read out as "Delete recipe" (Roel, 2026-12-13, from the autopilot question and his bug row of 13 Dec). It sits at the end of the top row of a saved recipe's first page, where Import sits on a new recipe.

**Alternatives**
- **A round bin icon button (chosen):** the Dutch title "Recept bewerken" stays on one line from 390 px; a bin is a known sign for delete.
- The word "Delete" / "Verwijderen" (recommended): the clearest, but "Recept bewerken" takes two lines at 360 to 412 px.
- "Delete" / "Wissen": the Dutch title is on one line only from 412 px.

**Why:** the title stays on one line on most phones. **Undo:** cheap, the app only.

## 10. Where does the question "Delete this recipe?" show?

**Decision:** in a dialog over the dimmed page, like Share (Roel, 2026-12-13, from the autopilot question).

**Alternatives**
- **A dialog over the dimmed page (chosen):** nothing on the page moves, and the focus stays inside the dialog until it is answered.
- The same red notice right under the top row (recommended): reuses the old code, but the form moves down.

**Why:** the question stands apart from the form. **Undo:** cheap, the app only.

## 11. How does the recipe page's top row fit the Pin button?

**Decision:** Edit becomes a round pencil button with no text, like Share, Print and Pin, in the order Back, Edit, Share, Print, Pin (Roel, 2026-12-13, from the autopilot question). Its name is "Edit", in Dutch "Bewerken"; the other Edit buttons (variations) still say "Wijzig".

**Alternatives**
- **Icon-only Edit (chosen):** all five items fit on one line at 360 and 390 px, English and Dutch; at 320 px Pin wraps (Edge, 2026-12-13).
- A shorter back button, for example "Back" instead of "Recipes": less clear where it goes.
- Leave it: Edit goes to a second line at 360 px in both languages and at 390 px in Dutch (Edge).

**Why:** everything fits on one line. **Undo:** cheap.

**Replaced by** [record 12](#12-how-does-the-recipe-pages-top-row-fit-share-print-and-pin) (2026-12-13): Share, Print and Pin move into a More menu, so the row is Back, Edit and More.

**Replaces** [record 6](#6-which-words-go-on-the-back-buttons).

## 12. How does the recipe page's top row fit Share, Print and Pin?

**Decision:** a round More button with three vertical dots opens a menu with Share, Print and Pin; Edit stays visible next to Back (Roel, 2026-12-13, from a line of the plan's Bugs and changes table; alternatives from Roel, 2026-12-18).

**Alternatives**
- **A More menu (chosen).**
- No other options were weighed: Roel's wish.

**Why:** the row held five buttons, and at 320 px Pin wrapped to a second line ([record 11](#11-how-does-the-recipe-pages-top-row-fit-the-pin-button)). **Undo:** cheap: the four buttons come back in one client change.

**Replaces** [record 2 of Printing](20261208-printing.md#2-what-does-the-print-button-look-like).

**Replaces** [record 11](#11-how-does-the-recipe-pages-top-row-fit-the-pin-button).

**Replaced by** [record 13](#13-where-does-the-edit-button-sit-on-the-recipe-page) (2026-12-14): Edit sits next to More at the right, not next to Back.

## 13. Where does the Edit button sit on the recipe page?

**Decision:** on an existing recipe, Edit sits right next to the More button at the right end of the top row, and Back is alone at the left (Roel, 2026-12-14, from a line of the plan's Bugs and changes table).

**Alternatives**
- **Edit next to More (chosen):** the two actions belong together, as in the mockup.
- Edit next to Back (as built, [record 12](#12-how-does-the-recipe-pages-top-row-fit-share-print-and-pin)): Back and Edit read as one group.

**Why:** the actions belong together. **Undo:** cheap: a wrapper element and its style.

**Replaced by** [record 18](#18-where-do-add-to-shopping-list-and-add-to-week-plan-go-on-the-recipe-page) (2026-12-17), in part: "+" joins Edit and More.

**Replaces** [record 12](#12-how-does-the-recipe-pages-top-row-fit-share-print-and-pin), in part.

## 14. Which pages block pull-to-refresh?

**Decision:** the pages where a reload loses work or makes no sense block pull-to-refresh: cooking mode, the editor, a contributed variation, the import, the food rules, People (the invite form), and any page while the sign-in form shows. Roel left the choice per page to Claude (2026-12-14, from a line of the plan's Bugs and changes table).

**Alternatives**
- **Block per page (chosen):** a pull on a read page still shows the newest data; the CSS value `contain` keeps the overscroll glow.
- Block everywhere: no accidental reload, but no pull to refresh a list either.
- Keep everywhere: a pull loses the editor's text, the import's photo or the cook's place.

**Why:** an accidental pull must not lose work or restart cooking mode. **Undo:** cheap: one CSS rule and a class on seven pages.

**Note (2026-12-19):** the class is on eleven pages now, see [App updates](../features/app-updates.md#pull-to-refresh).

## 15. What does the phone's Back button do while a popup menu is open?

**Decision:** Back closes the More menu and the sort menu and stays on the page. Roel picked "try first, then fix" (2026-12-14, from the autopilot question).

**Alternatives**
- **Try on the Zenfone, then give both menus a history entry (chosen):** the same way cooking mode's "All steps" works, with no script call to open a menu.
- Only the More menu: the sort menu keeps leaving the page.
- Leave Back as it is: Back leaves the page with a menu open.

**Why:** Back should close an open popup, and the history entry adds no script call at start. **Undo:** cheap: code only.

## 16. Where is the shared code of the More and sort menus built?

**Decision:** in the "Seen nearby: client and app code tidy" PR, as one base class, `PopupMenuBase`. It holds the open, close, focus and Back code of the menus of [record 12](#12-how-does-the-recipe-pages-top-row-fit-share-print-and-pin) and [record 15](#15-what-does-the-phones-back-button-do-while-a-popup-menu-is-open) (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **In this PR (chosen):** Back is kept once for both menus.
- Move the base class to the UI PR.
- Drop the base class: about 45 duplicated lines stay in each menu.

**Why:** one place for Back. **Undo:** easy.

## 17. How is the phone's Back on the start screen fixed?

**Decision:** stop stacking history entries, and look for the black page on a phone with the app installed (Roel, 2026-12-17, from the autopilot question).

**Alternatives**
- **Stop stacking, then reproduce on the Zenfone (chosen):** a move to the start screen adds no entry, and a back button whose target is the entry before goes back to it. A black page that is still there is looked for with the app installed.
- Only stop stacking: the black page may stay.
- Wait for Roel to test on his Pixel first.

**Why:** the black page also shows right after the app opens, so stacking alone does not explain it. **Undo:** easy, code only (`BackLink`, `NavigationHistory`).

## 18. Where do "Add to shopping list" and "Add to week plan" go on the recipe page?

**Decision:** into a "+" button in the top row, left of Edit and More, that opens a popup with both (Roel, 2026-12-17, from a note line; alternatives from Roel, 2026-12-18).

**Alternatives**
- **"+" popup in the top row (chosen):** the Ingredients section loses two buttons, and an "Add to my recipes" row can join later.
- **In the More menu:** no new button in the top row, but the two actions hide among the other actions.

**Why:** Roel's note asked for them "at the top under a '+' button". **Undo:** cheap: client only.

**Replaces** [record 13](#13-where-does-the-edit-button-sit-on-the-recipe-page), in part: the top row now holds Back, then "+", Edit and More.

**Replaces** [record 3 of Shopping list](20261210-shopping-list.md#3-how-do-recipes-get-onto-the-shopping-list), in part.

## 19. Are there text links in the app?

**Decision:** no: an in-app move in or beside a sentence is a button (Roel, 2026-12-17, from a note line: "Don't use those at all anymore"; alternatives from Roel, 2026-12-18). Cards, back buttons, the name of a recipe or variation in a list, timer rows and outside links stay.

**Alternatives**
- **Buttons, some links stay (chosen):** a `GoButton`, 44 px, with the same address.
- **Links styled as buttons:** 44 px, and they keep the address, but they are still links, if links are what fails in the installed app.
- **Buttons everywhere:** one rule, but cards and names in lists lose what a link does.

**Why:** Roel says text links do not work in the installed app; the cause was not measured. **Undo:** easy: markup only.

## 20. In which order are the start screen's buttons?

**Decision:** from the left: the person button, Filters, Search, New (Roel, 2026-12-17, from a note line; alternatives from Roel, 2026-12-18).

**Alternatives**
- **Person, Filters, Search, New (chosen).**
- **The old order:** Search, Filters, person, New: the person button sits between other buttons.
- **The person button next to New:** its place in [record 15 of Groups](20261214-groups.md#15-where-is-the-whos-eating-button).

**Why:** Roel's pick; the menus open the same, under the title line. **Undo:** easy: the order of the markup.

**Replaces** [record 15 of Groups](20261214-groups.md#15-where-is-the-whos-eating-button), in part: the button is first of the row, not next to "New".

## 21. What do the back buttons say?

**Decision:** every back button says "Back" ("Terug") with its chevron, and its accessible name names the target, "Back to Recipes" (Roel, 2026-12-17, from a note line: "Back everywhere, unless you can think of a better text or icon").

**Alternatives**
- **"Back" plus the target in the accessible name (chosen):** short, and a screen reader still hears where it goes. No better text or icon was found.
- The page name on the button (as built, [record 6](#6-which-words-go-on-the-back-buttons)): clearer by sight, but wider, so a title has less room on a small phone.
- The chevron alone: the smallest, but less clear than a word.

**Why:** Roel's wish; it frees width in every top row. **Undo:** easy: client only (`BackLink` and the pages' targets).

**Replaces** [record 6](#6-which-words-go-on-the-back-buttons).

## 22. Does an open meal form block pull-to-refresh and the automatic update?

**Decision:** yes: the open meal form of the week plan carries `no-pull-refresh` (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **Block them while the form is open (chosen):** the typed days, people and servings are not lost. The pages keep the pull when no form is open.
- Design it first: a row in Bugs and changes, the form stays as it is for now.

**Why:** the form lives only in memory, and [record 14](#14-which-pages-block-pull-to-refresh) says such pages block the pull. **Undo:** easy: one class on `WeekMealForm`.

## 23. In which order are the Find page's buttons?

**Decision:** Filters, then search, the start screen's order (Roel, 2026-12-18, from the autopilot question). Builds on [record 20](#20-in-which-order-are-the-start-screens-buttons).

**Alternatives**
- **Filters, then search (chosen):** the same two buttons keep their place on both pages.
- Search, then Filters (as built): the two buttons swap places between the start screen and Find.
- Design it first: a row in Bugs and changes.

**Why:** one habit for both pages. **Undo:** easy: move one element in `FindPage.razor`.

## 24. What does the button that closes a form say?

**Decision:** the form and question buttons that said "Back" or "Cancel" say "Close" ("Sluiten"); `BackLink` at the top of a page keeps "Back" (Roel, 2026-12-18, from the autopilot question and a change request). Where a form has a Save, its row is Close at the left, Save at the right end; the questions and the stacked buttons of the contributed variation page keep their order.

**Alternatives**
- **"Close" on every button that closes a form or question (chosen):** "Back" only leaves the page.
- "Close" on the ingredients page only (recommended by Claude): the other forms keep "Back".
- Keep "Back" and "Cancel".
- "Cancel" on the ingredients page.

**Why:** one word for closing a form and leaving the page confused Roel. **Undo:** easy: two resource keys and the button order.

**Replaced in part by** [record 29](#29-what-does-the-safe-button-of-a-delete-or-remove-question-say) (2026-12-19): delete and remove questions say "Keep it".

## 25. Do buttons that open a next step end in dots?

**Decision:** no. A button or link that only opens a next step (a question, a menu, a page that asks) says its word and nothing more: "Remove" / "Verwijder" on People, "Delete my account" / "Mijn account verwijderen", "Share" / "Delen" (Roel, 2026-12-18, from a consistency request). Follows [record 12 of Admin ingredients](20261218-admin-ingredients.md#12-what-does-the-ingredient-forms-remove-button-say) and [record 13](20261218-admin-ingredients.md#13-what-is-the-screen-reader-name-of-the-ingredient-forms-remove-button).

**Alternatives**
- **No dots on every such button (chosen):** one rule; the next step says what happens.
- Keep the dots everywhere except the ingredient form's Remove.

**Why:** consistency with the ingredient form. Status texts ("Loading…") keep their dots. **Undo:** easy: six resource values.

## 26. How does the Find title fit at 320 px in Dutch?

**Decision:** the Dutch title of the Find page says "Zoeken", not "Recepten zoeken"; the button that opens the page keeps its name (Roel, 2026-12-19, in his own words, to a maintenance finding).

**Alternatives**
- **"Zoeken" (chosen):** the page is about recipes anyway; short enough to sit beside the buttons.
- "Recepten": also short, but the start screen is "Recepten" too.
- A new layout below 360 px: bigger change, not measured.

**Why:** a short title needs no new layout. English stays "Find recipes". **Undo:** easy: one resource value (`FindTitle`).

## 27. What does Back do after the editor saves?

**Decision:** Publish, Save and Save as draft leave the editor's pages out of the history: Back from the recipe goes to the page before the editor (Roel, 2026-12-19, from the autopilot question). Back while editing still steps through page 3, 2 and 1.

**Alternatives**
- **Skip the editor's entries (chosen):** a saved recipe is not a place to go back into.
- The editor as one entry: Back while editing leaves it at once.
- Leave it: Back opens the closed editor.

**Why:** Back after a save must leave the recipe, not reopen a form. **Undo:** easy: client only.

## 28. What does Back do after an import fills the form?

**Decision:** the Import page is skipped: Back from the new recipe goes to the page before Import (Roel, 2026-12-19, from the autopilot question). Opened by its address, Import is replaced.

**Alternatives**
- **Skip Import (chosen):** it is a back button whose target is the entry before ([record 17](#17-how-is-the-phones-back-on-the-start-screen-fixed)).
- Keep Import for a second try.

**Why:** an imported draft is one step on. **Undo:** easy: one call.

## 29. What does the safe button of a delete or remove question say?

**Decision:** "Keep it" ("Bewaren") on all 10 questions that delete or remove something; forms and other questions keep "Close" (Roel, 2026-12-19, from the autopilot question). The Share dialog's "Stop sharing" keeps "Close".

**Alternatives**
- **"Keep it" on every delete or remove question (chosen):** the word says what happens to the data.
- "Close" everywhere (recommended by Claude).
- Leave the 5 that had "Keep it".

**Why:** one word for one kind of question. **Undo:** easy: resource keys.

**Replaces** [record 24](#24-what-does-the-button-that-closes-a-form-say) in part.

## 30. Which way do buttons that are off during a call keep their focus?

**Decision:** all 53 buttons whose off state came from a busy flag get `aria-disabled="true"` and the same dimmed look; a press does nothing until the call ends (Roel, 2026-12-19, from the autopilot question). Buttons off for another reason stay `disabled`.

**Alternatives**
- **All of them, one way (chosen):** `disabled` drops the focus to the page.
- Only the buttons named in the bug list.
- Keep `disabled` and restore the focus after.

**Why:** one way everywhere. **Undo:** medium: 23 files.

## 31. Where does the focus go after "Send a new code"?

**Decision:** a send that starts the one-minute wait moves the focus to the code field; the button stays `disabled` while the wait runs (Roel, 2026-12-19, from the autopilot question). [Record 30](#30-which-way-do-buttons-that-are-off-during-a-call-keep-their-focus) holds for the button.

**Alternatives**
- **Focus the code field (chosen):** the new code is typed there.
- `aria-disabled` on the button during the wait: changes record 30, which keeps `disabled` for a button off for another reason.
- Leave the focus on the button.

**Why:** the new code is typed in the code field, and "too many tries" shows under it. **Undo:** easy, one line.

## 32. How do the Settings tick boxes and the time pick behave while their call runs?

**Decision:** they get `aria-disabled="true"` during their call, the same dimmed look, and a guard in `app.js`: a click or Space does nothing, and a pick on the select is put back (Roel, 2026-12-19, from the autopilot question).

**Alternatives**
- **`aria-disabled` with the guard (chosen):** one way for every control, and the focus stays.
- Keep `disabled` and give the focus back after the call.
- Leave them as they were.

**Why:** one way for every control that is off during its call. **Undo:** easy, client only.

## 33. Are the Share dialog's author switch and the photo field's file input fixed too?

**Decision:** no, they stay out of this bundle; the UI text test leaves out those two matches (Roel, 2026-12-19, from the autopilot question).

**Alternatives**
- **Keep to the four items (chosen):** the bundle's scope stays fixed.
- Include both.
- The Share dialog's switch only.

**Why:** the same busy `disabled` flaw is real there, but the bundle was scoped to four items. **Undo:** easy, a later fix.
