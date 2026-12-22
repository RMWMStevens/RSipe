# Recipe editor

A three-page editor adds and changes recipes. Before a recipe is published, checks make sure that every ingredient is named in a step and that no text holds a gap (`...`, three or more dots, or `…`): a spot the AI reader could not read. The recipe list is in [Recipes](recipes.md) and the recipe page in [Recipe page](recipe-page.md); the rules and the data in [Recipe data](recipe-data.md), and the API in [Recipe API](recipe-api.md).

## The editor

`/app/recipes/new`, then `/app/recipes/{id}/edit`, `…/edit/ingredients` and `…/edit/steps`.

```mermaid
block-beta
    columns 1
    p1["Page 1: ‹ Back · title · Import (new recipe) or bin (saved recipe), then language, name, description, types, yield (people, pieces or tins), source, Page 1 of 3, Next"]
    p2["Page 2: ‹ Back · Ingredients, then ingredient lines and sections, each line: amount, unit, ingredient, note, don't scale, Page 2 of 3, Next"]
    p3["Page 3: ‹ Back · Steps, then layout, steps with minutes, ready-in time, Page 3 of 3, Publish or Save as draft"]
    p1 --> p2
    p2 --> p3
```

- **Types** are toggle buttons, most common first: Dinner, Lunch, Breakfast, Dessert, Baking, Side, Snack, Basics, Drink. As many as fit on two lines show first, with a "…" button at the end of the second line; when all nine fit on two lines there is no "…". The rest sit on a third line that shows after "…", or at once when the recipe has one of them. The count follows the width of the lines: `js/type-row.js` measures a hidden copy of the row (`ResizeObserver`) and wraps the chips the way the browser does (`fitCount`, with "…" last), so a Dutch name or a wider window moves chips between the lines. A chip keeps room for its check mark, so picking a type moves no other one. The filters panel uses the same picker, see [Search and filters](search.md). `js/type-row.js` loads with `JSHost.ImportAsync` after the picker's first render, not at the start of the app (see [Fast start](../fast-start.md), rule 7). If it does not load, the picker keeps five types on its first lines, and the warning "Type row script did not load…" is logged.
- **Language:** page 1 starts with "Language of the recipe", above Name, with no hint: one rounded two-part switch, the Dutch flag and "Dutch" on the left and the UK flag and "English" on the right (the words are in the app's language; the flags are inline SVG in `LanguageFlag`, because Chrome and Edge on Windows draw emoji flags as two letters). The picked part is filled with `--accent` and bold, so the pick is not shown by colour alone (6.65:1 dark and 5.80:1 light on the fill, the outline 5.24:1 and 3.95:1 on the page). Under it are two real radio buttons (`LanguageChoice`): the arrow keys move the pick, each part is 44 px high with 0.75rem side padding, and the focus ring sits round the focused part. The parts wrap below 195 px. With `Auto` the same component adds the automatic choice in the middle, as the [import page](import.md#what-the-user-sees) and the Settings pills do. A new recipe starts with the app's language (or the import's), and a recipe saved before the field existed starts with a guess from its text, else the app's language. New ingredient names are saved in it ([Recipe language](recipe-data.md#recipe-language)). A [contributed variation](contributed-variations.md#the-app) has the same choice for its own text.
- **Source:** three radio buttons under the yield, in this order: My own recipe, From a product (a box or pack), From a website. The fields under them follow the pick, not the order: a website has its name and link, a product has the scan button, the brand, the name, the link and the box photo. The stored `SourceKind` values do not depend on the order (`Kinds` in `EditBasics.razor`).
- **The top row** of each page is the [back button](navigation.md#the-back-button) and the page's title, which sits in the middle of the page from 360 px wide (see [Navigation](navigation.md#the-back-button)). The button says "Back": on page 1 it goes to the recipe, or to the start screen for a recipe never saved, dropping what was typed and not saved; on pages 2 and 3 it goes to the page before. After Publish, Save or Save as draft the editor's pages are out of the history, so Back from the recipe goes to the page before the editor ([History after a save](history-after-a-save.md)).
- **The page count** ("Page n of 3", "Pagina n van 3") is the first item of the block at the bottom of each page, centred, right above Next (pages 1 and 2) or above Publish or Save (page 3).
- **Next** saves a new recipe or a draft, so nothing typed is lost. After the first save of a new recipe, page 1's address becomes `/app/recipes/{id}/edit`, so the browser's Back from page 2 returns to it with what was typed. A published recipe saves only with "Save" on page 3, so others never see half an edit. Next, and Back on pages 2 and 3, keep what was typed: `RecipeEditor` holds the recipe while the editor is open; Back on page 1 drops it.
- **Page 2:** tap a line to change, move or remove it. "+ Section" starts a heading such as "For the sauce". A line moves past its neighbour, or into the next section at a section's edge. The ingredient field suggests catalogue names in either language that match the typed text, ignoring case and accents: the same name first, then names that start with it, then names that hold it. Page 2 loads the catalogue each time it opens, so ingredients that other members' published recipes use show up (what the catalogue holds for a member: [Who sees and changes what](recipe-data.md#who-sees-and-changes-what)). "+ New ingredient" adds a new one to the catalogue when the recipe saves, in the recipe's language. A name with a gap (`...` or `…`) is refused, on a draft too: a gap never becomes a catalogue ingredient.
- **Page 3:** each step has a move control around its number: up above it, down below it. In the prep-first layout, moving the last prep step down makes it the first cook step, and back. "Ready in" shows the sum of the step durations until the author types another number. The [list of missing ingredients](ingredient-coverage.md) sits above the buttons.
- **Photos:** page 1 has a "Dish photo" field, and a "Box photo" field for a product recipe. A picked photo is sent right after the recipe saves, see [Photos](photos.md#when-a-photo-is-saved).
- **Import:** a new recipe has a small "Import" button at the end of the top row, which opens the import page; the edit page of an existing recipe has the bin button there instead (see Delete below). In Dutch the button says "Import." (with the dot, as a short form of "Importeren"), so the title "Nieuw recept" fits on one line at 390 px (it wraps to two lines at 360 px).
- **After an import** the editor starts with the imported recipe, a banner at the top of page 1 with a summary and the advice to put the steps in the author's own words (it has a close button), and a "Check this line" mark under the lines the import could not read whole or read with a US pint, quart, gallon or fl oz (the last with the UK value): see [Recipe import](import.md). A recipe typed by hand shows none of these.
- **Delete** is a round bin button at the end of the top row of page 1 of a saved recipe (draft or published), where Import sits on a new recipe. Its accessible name is "Delete recipe" ("Recept verwijderen"). A tap opens a modal dialog over the dimmed page (`DeleteRecipeDialog`, the look of the Share dialog): the heading `Delete "{name}"?`, the line "This can't be undone." and the buttons "Delete" and "Keep it". The focus starts on "Keep it", so Enter never deletes by accident. While the page saves or uploads a photo, the bin is dimmed. "Keep it", Escape or a tap on the dimmed page close the dialog and the focus goes back to the bin. "Delete" closes it, deletes the recipe, takes it out of the list kept on the device (`RecipeListStore.Remove`), and goes to the start screen (a 404 counts as deleted). While it deletes, "Next" is dimmed too. When the server refuses, the dialog is closed and the page shows "Couldn't delete the recipe. Try again." at the top; a signed-out answer ends the session. Pages 2 and 3 have no bin.
- **Space under an add button:** an add button ("+ Prep step", "+ Cook step", "+ Step") that a heading or a field follows on page 3 has 24 px below it (`#steps-panel > .button-outline:has(+ h2, + .field)` in `css/editor-fields-and-notices.css`), the same as the space above page 2's "Variations".
- **Errors** show under their field, with an icon, before anything is sent: the editor runs the same rules as the server (`RecipeRules`). An error on another page shows at the top with a button that opens that page. A gap (`...` or `…`) in the name, description, a section, a note, a step or a variation blocks publishing and shows "There are three dots (...) in this text. Fill in that spot."; a draft may keep it. In a new ingredient's name it blocks every save, with "Fill in the ingredient: three dots (...) are not a name." A link, email address or phone number in a text is such an error, and its message names the bit to take out; invisible characters are taken out of the draft at a save ([Links, contact details and invisible characters](recipe-api.md#links-contact-details-and-invisible-characters)). A recipe over the [size budget](recipe-api.md#the-size-budget) has no field to blame: Save, Next and Publish show "This recipe is too long to save. Shorten a step, the description or a variation, or remove one." in the notice at the top of the page the cook is on (`EditorNotices`), send nothing and keep what was typed. A 413 from the server or Apache shows the same message, not "Couldn't save".
- **A save from an older version** gets 409: the editor says the recipe changed on another device, keeps what was typed, and offers to load the newest version.

## Keyboard focus

On pages 2 and 3 a button often goes away with the thing it changed, which would drop the focus to the top of the page. Each such action puts it on what takes the button's place ([record 12 of Buttons and focus](../decisions/20261213-buttons-and-focus.md#12-is-the-lost-focus-on-editor-pages-2-and-3-fixed-now)). The variations part also shows on the [contributed variation](contributed-variations.md#the-app) page, with the same rules.

| Action | The focus goes to |
|---|---|
| Open a line or a change; open a section title | The form (named after what it changes) |
| "+ Section" | The section's name field. "+ Ingredient", "+ Add" and "Next" start in the ingredient field |
| Close or save a form of page 2 | The line, change or section title it came from. After an added line: "+ Ingredient". Close of a new section: "+ Section" |
| Save a section with no name; remove a section | The first line that was in it |
| Move a line | The pressed arrow, or the other one when the line reached the end |
| Remove a line or a change | The one now in its place, else the one before, else "+ Ingredient" or "+ Replace" |
| "Keep it" on a line | The form's Remove |
| "+ Replace", "+ Leave out" | The line pick (the pick's panel when no line is left); its Close and "Leave it out" go back to the button that opened it |
| Variation Remove, then "Keep it" | "Keep it", then that variation's Remove |
| Remove a variation | The Remove of the variation in its place, else of the one before, else "+ Variation" |
| Remove a step | The text of the step in its place, else of the one before, else the add button |
| "Use original"; remove a variation's own step | "Replace step" of the step it replaced or followed, else "Add a step" |
| "Comes after" of a variation's own step | The same select, in the step's new place |

A step's move arrows keep the focus as before. The − and + buttons that reach their limit on the week and shopping pages stay `disabled` ([record 7 of Buttons and focus](../decisions/20261213-buttons-and-focus.md#7-which-way-do-buttons-that-are-off-during-a-call-keep-their-focus)).

## Ingredient coverage

A published recipe names every ingredient in at least one step: page 3 of the editor lists the missing ones, and publishing is blocked until none is left. How the names match, and the server's check, are in [Ingredient coverage](ingredient-coverage.md).

## Files

- The bin icon of the editor's delete buttons: `src/RSipe.Client/Components/BinIcon.razor`.
- `src/RSipe.Client/wwwroot/css/editor-fields-and-notices.css` (the editor rules)
- `src/RSipe.Client/Services/TypeRowScript.cs`, `src/RSipe.Client/wwwroot/js/type-row.js`, `src/RSipe.Client/Components/TypePicker.razor` (the types row)
- The delete dialog: `src/RSipe.Client/Components/DeleteRecipeDialog.razor`, `src/RSipe.Client/Pages/Editor/EditBasics.razor`, `src/RSipe.Client/Services/BrowserDialog.cs`, `src/RSipe.Client/wwwroot/js/app.js`
- The keyboard focus: `src/RSipe.Client/Pages/Editor/EditIngredients.razor`, `EditSteps.razor`, `src/RSipe.Client/Components/IngredientForm.razor`, `VariationsEditor.razor`, `VariationSteps.razor`, `StepCard.razor`, `src/RSipe.Client/Services/ListFocus.cs`, `tests/RSipe.App.Tests/EditorFocusTests.cs`, `ListFocusTests.cs`
- The files of the coverage check are in [Ingredient coverage](ingredient-coverage.md#files)
- The size message: `src/RSipe.Client/Pages/Editor/EditorPage.cs` (`TakeTooBig`), `src/RSipe.Client/Components/RecipeText.cs`, `EditorNotices.razor`
- The language choice: `src/RSipe.Client/Components/LanguageChoice.razor`, `src/RSipe.Client/Pages/Editor/EditBasics.razor`, `src/RSipe.Client/Services/RecipeEditor.cs`, `RecipeDraft.cs`, `src/RSipe.Client/wwwroot/css/editor-fields-and-notices.css` (`.lang-switch`); `tests/RSipe.App.Tests/RecipeLanguageDraftTests.cs`
