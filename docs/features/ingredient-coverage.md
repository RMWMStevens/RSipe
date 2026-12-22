# Ingredient coverage

A published recipe names every ingredient in at least one step. Page 3 of the editor lists the ones the steps still miss, right above the progress bar and the buttons, so the author can fix it before saving. When no ingredient is missing, nothing about it shows.

The rest of the editor is in [Recipe editor](recipe-editor.md). Requirements: the coverage check's R1 to R10 (its bar replaced by missing ingredients R1 to R11).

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

## Matching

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

## Short words

The catalogue holds, for the ingredients that need them, the shorter words cooks write: "boter" for roomboter, "kaas" for geraspte kaas, "olie" for olijfolie, "kip" for kipfilet and kippendij, "knoflook" for teen knoflook. They are in the column `Ingredients.ShortNames` (one text, the words of both languages separated by `;`), come to the client in `IngredientName.ShortNames`, and `CoverageIngredient.Of` adds them to the names the matching reads. So the coverage check, the amounts in steps, the strike-through of avoided ingredients and a variation's swaps all count them, and a replaced line keeps the short words of both lines.

- A name beats a short word that is the same words: with "ui" and "rode ui" in a recipe, "ui" in a step is a mention of "ui" only.
- A short word that only short words have counts for each ingredient that has it: "kaas" covers geraspte kaas and parmezaanse kaas both. The list leaves out words that mean another food for that ingredient: no "kaas" for pindakaas, no "butter" for peanut butter. A short word that is also another ingredient's name ("paprika" for red pepper, "gember" for ground ginger) loses to that name when both are in the recipe.
- The list is `src/RSipe.DAL/Seed/20261213-short-names.csv` (`name_en,name_nl,short_names`), found by the normalized English name, and the migration `AddIngredientShortNames` adds the column and fills it from the file (`ShortNamesSeed`, as `GramsPerCupSeed`). Like the other seed files it never changes once shipped. `ShortNamesSeedTests` checks that every row names a catalogue ingredient by both names, that no short word is a name of the ingredient itself or twice on a row, and pins the file's SHA-256. The words are Claude's list, checked by Roel after the merge. `AddDutchIngredients` adds the words of new rows and longer lists for older ones, from `20261222-dutch-short-names.csv`. `RemoveCustardWord` clears the word that file gives custard powder, so custard powder has none: a line or a step with the English milk sauce's name is not that powder, which is vegan.
- The text import reads them too, with a stricter rule: a short word that two ingredients have matches neither ([Recipe import: reading text](import-text.md)).
- The editor's ingredient field and the ingredient filter find by them too, after every ingredient whose own name matches ([Recipe editor](recipe-editor.md#the-editor)).
- A client or server of an older release ignores the field or sends none: the matching then reads the names only.

## On the server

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

## Scope

The check covers the recipe as a whole, and each variation as the cook reads it ([Variations](variations.md)). A step's ingredients are found by matching names, and nothing about it is stored.

## Files

- `src/RSipe.Client/Components/MissingIngredients.razor`, `src/RSipe.Client/wwwroot/css/editor-fields-and-notices.css` (the editor rules and the "missing-ingredients" block)
- The short words: `src/RSipe.DAL/Seed/20261213-short-names.csv`, `ShortNamesSeed.cs`, `ShortNamesSeedRow.cs`, `src/RSipe.DAL/Migrations/20261213115942_AddIngredientShortNames.cs`; `tests/RSipe.App.Tests/ShortNamesSeedTests.cs`, `tests/RSipe.Lib.Tests/Recipes/ShortNamesTests.cs`
- The words of the Dutch kitchen ingredients: `src/RSipe.DAL/Seed/20261222-dutch-short-names.csv`, `src/RSipe.DAL/Migrations/20261222071940_AddDutchIngredients.cs`, `20261222210232_RemoveCustardWord.cs`; `tests/RSipe.App.Tests/DutchIngredientsTests.cs`
- The matching: `src/RSipe.Lib/Recipes/IngredientMentions.cs`, `IngredientMention.cs`, `IngredientCoverage.cs`, `CoverageIngredient.cs`
- `tests/RSipe.Lib.Tests/Recipes/IngredientMentionsTests.cs`, `tests/RSipe.Lib.Tests/Text/TextNormalizerTests.cs`, `tests/RSipe.App.Tests/VariationDraftTests.cs` (`MissingByTab`)
