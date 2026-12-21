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
- **Language:** page 1 starts with "Language of the recipe", above Name, with no hint: one rounded two-part switch, the Dutch flag and "Dutch" on the left and the UK flag and "English" on the right (the words are in the app's language; the flags are inline SVG, because Chrome and Edge on Windows draw emoji flags as two letters). The picked half is filled with `--accent` and bold, so the pick is not shown by colour alone (the text on the fill has 6.65:1 in the dark palette and 5.80:1 in the light one, the outline 5.24:1 and 3.95:1 on the page). Under it are two real radio buttons (`LanguageChoice` with `Switch`): the arrow keys move the pick, a screen reader says "1 of 2", each half is 44 px high and the keyboard focus ring sits round the focused half. The two halves wrap below 195 px. The import page keeps three radio buttons and its hint ([Recipe import](import.md)). A new recipe starts with the app's language (or the import's, see [Recipe import](import.md#what-the-user-sees)), and a recipe saved before the field existed starts with a guess from its text, else the app's language. New ingredient names are saved in it ([Recipe language](recipe-data.md#recipe-language)). A [contributed variation](contributed-variations.md#the-app) has the same choice for its own text.
- **Source:** three radio buttons under the yield, in this order: My own recipe, From a product (a box or pack), From a website. The fields under them follow the pick, not the order: a website has its name and link, a product has the scan button, the brand, the name, the link and the box photo. The stored `SourceKind` values do not depend on the order (`Kinds` in `EditBasics.razor`).
- **The top row** of each page is the [back button](navigation.md#the-back-button) and the page's title, which sits in the middle of the page from 360 px wide (see [Navigation](navigation.md#the-back-button)). The button says "Back": on page 1 it goes to the recipe, or to the start screen for a recipe never saved, dropping what was typed and not saved; on pages 2 and 3 it goes to the page before. After Publish, Save or Save as draft the editor's pages are out of the history, so Back from the recipe goes to the page before the editor ([History after a save](history-after-a-save.md)).
- **The page count** ("Page n of 3", "Pagina n van 3") is the first item of the block at the bottom of each page, centred, right above Next (pages 1 and 2) or above Publish or Save (page 3).
- **Next** saves a new recipe or a draft, so nothing typed is lost. After the first save of a new recipe, page 1's address becomes `/app/recipes/{id}/edit`, so the browser's Back from page 2 returns to it with what was typed. A published recipe saves only with "Save" on page 3, so others never see half an edit. Next, and Back on pages 2 and 3, keep what was typed: `RecipeEditor` holds the recipe while the editor is open; Back on page 1 drops it.
- **Page 2:** tap a line to change, move or remove it. "+ Section" starts a heading such as "For the sauce". A line moves past its neighbour, or into the next section at a section's edge. The ingredient field suggests catalogue names in either language that match the typed text, ignoring case and accents: the same name first, then names that start with it, then names that hold it. Page 2 loads the catalogue each time it opens, so ingredients that other members' published recipes use show up (what the catalogue holds for a member: [Who sees and changes what](recipe-data.md#who-sees-and-changes-what)). "+ New ingredient" adds a new one to the catalogue when the recipe saves, in the recipe's language. A name with a gap (`...` or `…`) is refused, on a draft too: a gap never becomes a catalogue ingredient.
- **Page 3:** each step has a move control around its number: up above it, down below it. In the prep-first layout, moving the last prep step down makes it the first cook step, and back. "Ready in" shows the sum of the step durations until the author types another number. The [list of missing ingredients](#ingredient-coverage) sits above the buttons.
- **Photos:** page 1 has a "Dish photo" field, and a "Box photo" field for a product recipe. A picked photo is sent right after the recipe saves, see [Photos](photos.md#when-a-photo-is-saved).
- **Import:** a new recipe has a small "Import" button at the end of the top row, which opens the import page; the edit page of an existing recipe has the bin button there instead (see Delete below). In Dutch the button says "Import." (with the dot, as a short form of "Importeren"), so the title "Nieuw recept" fits on one line at 390 px (it wraps to two lines at 360 px).
- **After an import** the editor starts with the imported recipe, a banner at the top of page 1 with a summary and the advice to put the steps in the author's own words (it has a close button), and a "Check this line" mark under the lines the import could not read whole or read with a US pint, quart, gallon or fl oz (the last with the UK value): see [Recipe import](import.md). A recipe typed by hand shows none of these.
- **Delete** is a round bin button at the end of the top row of page 1 of a saved recipe (draft or published), where Import sits on a new recipe. Its accessible name is "Delete recipe" ("Recept verwijderen"). A tap opens a modal dialog over the dimmed page (`DeleteRecipeDialog`, the look of the Share dialog): the heading `Delete "{name}"?`, the line "This can't be undone." and the buttons "Delete" and "Keep it". The focus starts on "Keep it", so Enter never deletes by accident. While the page saves or uploads a photo, the bin is dimmed. "Keep it", Escape or a tap on the dimmed page close the dialog and the focus goes back to the bin. "Delete" closes it, deletes the recipe, takes it out of the list kept on the device (`RecipeListStore.Remove`), and goes to the start screen (a 404 counts as deleted). While it deletes, "Next" is dimmed too. When the server refuses, the dialog is closed and the page shows "Couldn't delete the recipe. Try again." at the top; a signed-out answer ends the session. Pages 2 and 3 have no bin.
- **Space under an add button:** an add button ("+ Prep step", "+ Cook step", "+ Step") that a heading or a field follows on page 3 has 24 px below it (`#steps-panel > .button-outline:has(+ h2, + .field)` in `css/editor-fields-and-notices.css`), the same as the space above page 2's "Variations".
- **Errors** show under their field, with an icon, before anything is sent: the editor runs the same rules as the server (`RecipeRules`). An error on another page shows at the top with a button that opens that page. A gap (`...` or `…`) in the name, description, a section, a note, a step or a variation blocks publishing and shows "There are three dots (...) in this text. Fill in that spot."; a draft may keep it. In a new ingredient's name it blocks every save, with "Fill in the ingredient: three dots (...) are not a name." A link, email address or phone number in a text is such an error, and its message names the bit to take out; invisible characters are taken out of the draft at a save ([Links, contact details and invisible characters](recipe-api.md#links-contact-details-and-invisible-characters)). A recipe over the [size budget](recipe-api.md#the-size-budget) has no field to blame: Save, Next and Publish show "This recipe is too long to save. Shorten a step, the description or a variation, or remove one." in the notice at the top of the page the cook is on (`EditorNotices`), send nothing and keep what was typed. A 413 from the server or Apache shows the same message, not "Couldn't save".
- **A save from an older version** gets 409: the editor says the recipe changed on another device, keeps what was typed, and offers to load the newest version.

## Ingredient coverage

A published recipe names every ingredient in at least one step. Page 3 of the editor lists the ones the steps still miss, right above the page count and the buttons, so the author can fix it before saving. When no ingredient is missing, nothing about it shows.

```mermaid
block-beta
    columns 1
    top["‹ Back · Steps"]
    layout["Layout: (•) Prep first ( ) One list"]
    prep["Prep"]
    step1["① Snijd de kippendij en de knoflook fijn."]
    missing["Not in a step yet:<br/>• ui<br/>• gember<br/>[Vegan: 1 not in a step yet] (one button per other tab that misses, only with variations)<br/>You can publish once every ingredient is in a step."]
    actions["Page 3 of 3<br/>[Publish] [Save as draft]"]
```

- **The list** has the open tab's missing ingredients, once each: two lines of the same catalogue ingredient give one name. The names keep the order of the ingredient list and are the names the list shows (the app's language, the plural where the list shows one). A new ingredient shows its typed name. It is plain text (a bold line that names the list, and a `<ul>`): no chip, no button, no danger colour, and not pinned. A long name wraps. Without ingredients, or when every one is in a step, there is no list.
- **It follows each key:** the step text binds to `oninput`, so a name leaves the list as soon as the author types it, and comes back when it is deleted. A variation's step fields tell the page through `OnChanged`, because the list is the page's.
- **The line** under the list is in the grey of a note: "You can publish once every ingredient is in a step." on a draft, "You can save once every ingredient is in a step." on a published recipe. It shows from the start, while any tab misses an ingredient.
- **Other tabs:** with variations there is one button for each other tab (the original included) that still misses ingredients: "{tab}: {n} not in a step yet". It opens that tab and moves the focus to it. The area shows also when the open tab is complete, so it always says what holds back the button. A tab that misses one keeps its " !" mark.
- **Publishing is blocked** while one is missing: "Publish" on a draft and "Save" on a published recipe stop and send nothing. The buttons stay enabled: a disabled button can't take focus and doesn't say why. After each refused press the page opens the first tab with an error, and the line is a new element with `role="alert"`, so a screen reader announces it every time. Typing in a step, or removing or replacing one, makes it a plain note again. "Save as draft" and "Next" still save.
- **The page of a contributed variation** ([Contributed variations](contributed-variations.md)) shows the same list for its one variation, above its Save button, with the "save" line. A change to its steps or its ingredients works out the list again and makes the line a plain note.

### Matching

`IngredientMentions` in `RSipe.Lib` finds where a step names an ingredient. `IngredientCoverage.Missing` uses it to list the ingredients no step names, and the editor and the server both call that, so they agree. The [amounts in steps](scaling.md#amounts-in-steps) use `IngredientMentions` too, so the list and the amounts never disagree about what a step names.

- A step names an ingredient when one of its names stands in the step text as whole words: the name or the plural, in Dutch or English, from the catalogue; one of the catalogue ingredient's [short words](#short-words) ("boter" for roomboter); or the typed name of a new ingredient.
- Case and accents don't count (`TextNormalizer`), and `’` counts as `'`.
- A word is letters and digits. A hyphen or an apostrophe between two of them belongs to the word: "ui" is not in "uit" or "lente-ui", and "paprika's" is one word.
- A name of several words matches as a phrase: "rode ui".
- Where names overlap the longest wins: "rode ui" in a step is not also a mention of "ui".
- Words that are neither a name nor a short word don't count. Staples (salt, oil) need a step too.
- A name with no letter or digit (an emoji) can't be matched, so that ingredient never counts as missing: otherwise its recipe could never be published.
- A mention has the start and length of its words in the step text as the author wrote it. `TextNormalizer` folds and drops characters ("ß" becomes "ss", a soft hyphen goes), so it hands back the original index of each normalized character, and a combining accent right after a word stays inside the mention.
- A name that two ingredients share gives a mention for each, at the same place.

### Short words

The catalogue holds, for the ingredients that need them, the shorter words cooks write: "boter" for roomboter, "kaas" for geraspte kaas, "olie" for olijfolie, "kip" for kipfilet and kippendij, "knoflook" for teen knoflook. They are in the column `Ingredients.ShortNames` (one text, the words of both languages separated by `;`), come to the client in `IngredientName.ShortNames`, and `CoverageIngredient.Of` adds them to the names the matching reads. So the coverage check, the amounts in steps, the strike-through of avoided ingredients and a variation's swaps all count them, and a replaced line keeps the short words of both lines.

- A name beats a short word that is the same words: with "ui" and "rode ui" in a recipe, "ui" in a step is a mention of "ui" only.
- A short word that only short words have counts for each ingredient that has it: "kaas" covers geraspte kaas and parmezaanse kaas both. The list leaves out words that mean another food for that ingredient: no "kaas" for pindakaas, no "butter" for peanut butter. A short word that is also another ingredient's name ("paprika" for red pepper, "gember" for ground ginger) loses to that name when both are in the recipe.
- The list is `src/RSipe.DAL/Seed/20261213-short-names.csv` (`name_en,name_nl,short_names`), found by the normalized English name, and the migration `AddIngredientShortNames` adds the column and fills it from the file (`ShortNamesSeed`, as `GramsPerCupSeed`). Like the other seed files it never changes once shipped. `ShortNamesSeedTests` checks that every row names a catalogue ingredient by both names, that no short word is a name of the ingredient itself or twice on a row, and pins the file's SHA-256. The words are Claude's list, checked by Roel after the merge.
- The text import reads them too, with a stricter rule: a short word that two ingredients have matches neither ([Recipe import: reading text](import-text.md)).
- A client or server of an older release ignores the field or sends none: the matching then reads the names only.

### On the server

`RecipeRules.CheckCoverage` returns `steps.ingredients: NeedsIngredientsInSteps` when there is a step and an ingredient is named in none. It comes next to `CheckPublish`, because a save names a catalogue ingredient by id only: the caller brings the names. `RecipeOrchestrator` runs it for a publish (on the stored recipe) and for a save of a published recipe (after it resolves the lines, so a line that came by id has its catalogue names). A draft saves anyway. With no step, `NeedsStep` says it and this rule stays quiet. `CheckPublish` also refuses a gap (`HasGap`) in the name, description, ingredient sections and notes, steps, and variation names, steps and change lines; `CheckSave` refuses one in a new ingredient's name, so no save path creates a catalogue ingredient with a gap.

```mermaid
sequenceDiagram
    actor Cook
    participant Page as Page 3
    participant List as Missing list
    participant Step as Step field
    participant API as /api/v1/recipes
    Cook->>Step: types "snijd de ui"
    Step->>Page: oninput
    Page->>List: names from MissingByTab (Missing(ingredients, steps))
    List-->>Cook: "ui" leaves the list
    Cook->>Page: Publish while "gember" is in the list
    Page-->>List: refused, nothing sent
    List-->>Cook: "You can publish once every ingredient is in a step." (an alert)
    Cook->>Step: types "gember"
    Step->>Page: oninput
    Page->>List: the list is gone
    Cook->>Page: Publish
    Page->>API: PUT, then POST /publish
    API->>API: CheckPublish and CheckCoverage
```

### Scope

The check covers the recipe as a whole, and each variation as the cook reads it ([Variations](variations.md)). A step's ingredients are found by matching names, and nothing about it is stored.

## Files

- The bin icon of the editor's delete buttons: `src/RSipe.Client/Components/BinIcon.razor`.
- `src/RSipe.Client/Components/MissingIngredients.razor`, `src/RSipe.Client/wwwroot/css/editor-fields-and-notices.css` (the editor rules and the "missing-ingredients" block)
- `src/RSipe.Client/Services/TypeRowScript.cs`, `src/RSipe.Client/wwwroot/js/type-row.js`, `src/RSipe.Client/Components/TypePicker.razor` (the types row)
- The short words: `src/RSipe.DAL/Seed/20261213-short-names.csv`, `ShortNamesSeed.cs`, `ShortNamesSeedRow.cs`, `src/RSipe.DAL/Migrations/20261213115942_AddIngredientShortNames.cs`; `tests/RSipe.App.Tests/ShortNamesSeedTests.cs`, `tests/RSipe.Lib.Tests/Recipes/ShortNamesTests.cs`
- The delete dialog: `src/RSipe.Client/Components/DeleteRecipeDialog.razor`, `src/RSipe.Client/Pages/Editor/EditBasics.razor`, `src/RSipe.Client/Services/BrowserDialog.cs`, `src/RSipe.Client/wwwroot/js/app.js`
- The matching: `src/RSipe.Lib/Recipes/IngredientMentions.cs`, `IngredientMention.cs`, `IngredientCoverage.cs`, `CoverageIngredient.cs`
- `tests/RSipe.Lib.Tests/Recipes/IngredientMentionsTests.cs`, `tests/RSipe.Lib.Tests/Text/TextNormalizerTests.cs`, `tests/RSipe.App.Tests/VariationDraftTests.cs` (`MissingByTab`)
- The size message: `src/RSipe.Client/Pages/Editor/EditorPage.cs` (`TakeTooBig`), `src/RSipe.Client/Components/RecipeText.cs`, `EditorNotices.razor`
- The language choice: `src/RSipe.Client/Components/LanguageChoice.razor`, `src/RSipe.Client/Pages/Editor/EditBasics.razor`, `src/RSipe.Client/Services/RecipeEditor.cs`, `RecipeDraft.cs`, `src/RSipe.Client/wwwroot/css/editor-fields-and-notices.css` (`.lang-switch`); `tests/RSipe.App.Tests/RecipeLanguageDraftTests.cs`
