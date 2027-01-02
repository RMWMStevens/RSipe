# Admin ingredients

The admin has a page, `/app/ingredients` (a row on the account page, after "Swaps"), to look after the ingredient catalogue. It lists every ingredient: the ones members typed first ("Not checked": no diet or allergen labels yet), then the checked ones, with a search box, the number of recipes that use each, and an "Add ingredient" button. The admin fixes names, plurals, diet and allergens in the row, and removes an ingredient by saying which ingredient, or ingredients, take its place. A member sees none of it, only the effects: a fixed spelling, and a note on the recipe page once. Unused "Not checked" ingredients [go by themselves](#unused-ingredients-go-by-themselves).

The ingredients are the [recipe data](recipe-data.md#data)'s `Ingredients` table; the decisions are in [Admin ingredients](../decisions/20261218-admin-ingredients.md). On a wide window (840 x 480 px or more) the list is the left column and the form or remove question of the picked row the right one: [Wide layout](wide-layout.md#the-ingredients-page).

```mermaid
flowchart LR
    Page["/app/ingredients"] -->|"GET list, usage"| Read["Read"]
    Page -->|"POST add, PUT change"| Edit["Names, plurals, diet, allergens"]
    Page -->|"DELETE with replaceWith"| Move["Move everything to the replacements"]
    Daily["Daily sweep"] -->|"unused, Not checked"| Swept["Row deleted"]
    Edit -->|"new spelling"| Steps["Old word becomes the new in steps"]
    Move --> Steps
    Move --> Note["A note for each author"]
    Move --> Gone["Row deleted, names kept in RemovedIngredients"]
    Note -->|"recipe page"| Notice["ReplacedNotice: OK or Change"]
```

## What the admin can do

- **Add.** Names and plurals in Dutch and English, a diet and the allergens. The ingredient is checked at once. It is in every member's picker within an hour, or at the next app start ([the ingredient list](offline-drafts.md#the-ingredient-list)). A name another ingredient has in either language, ignoring case and accents, is refused (`NotUnique`).
- **Change.** The same fields. Both labels set make an unchecked ingredient checked (`LabelsVerified`); a checked one keeps both labels. Names keep their capitals. A name machine-made by the [translation](translations.md) shows a "Machine translated" mark until the admin saves a different text in that slot. Every save that changes something sets `EditedByAdminAt` (a save that changes nothing returns early), and a row with it set is never moved to the other language slot when a member saves a recipe in the other language (`MoveMisfiledNamesAsync`), also while it is unchecked.
- **Nutrition.** Add and change also set the NEVO food the ingredient is linked to (found by a search on the server) and its grams per piece, so a recipe can count it. A screen reader hears how many foods the search found, or "The first 20 foods are shown." at the limit (`IngredientAdminRules.NevoSearchMax`, [record 17](../decisions/20261218-admin-ingredients.md#17-does-the-nevo-search-say-how-many-foods-it-found)). An empty value clears the link or the weight. The fields, the search call and the rules are in [Nutrition](nutrition.md#the-admins-part). A change in them raises the `ContentStamp` of the recipes that use the ingredient, as a label change does.
- **Spelling.** A changed name or plural changes the old word in every step that uses it, as a whole word: the steps of recipes, variations and contributed variations, and the "instead of" text of a contributed change (`StepWords.Replace`). Only names and plurals count, never the short words ([Recipe API](recipe-api.md)), because a short word can belong to several ingredients. A phrase of another ingredient of the same recipe keeps its words ("red onion" when "onion" changes). A word the ingredient still has in another name or plural slot is not swapped (a name moved from one language slot to the other, or one slot of a name both languages share), so a step never gets the other language's word. When a remove swaps a word that both slots of the old ingredient share, a recipe takes the replacement's name in its own language (`WordSwap.Language`, `StepRewriter`). The page says how many recipes this reaches.
- **An ingredient that is gone.** When a save or a remove finds the ingredient removed already (`404`), the page loads the list again and shows "This ingredient no longer exists. The list is loaded again." in its status line above the list (`IngredientsPage.RowGoneAsync`); the next load clears it.
- **The form's buttons.** One row in the open edit form: "Close" and "Remove" at the left, "Save" at the right end (`form-save`, `margin-left: auto`, so Save stays at the right end also when it wraps to a line of its own, as the Dutch "Sluiten" does on a phone of 320 px, [record 11](../decisions/20261218-admin-ingredients.md#11-where-do-the-buttons-of-the-ingredient-forms-sit)). The add form has "Close" at the left and "Add" at the right end. "Close" closes the form, drops what was typed and stays on the page; the "Back" at the top of the page leaves for the account page ([record 4 of Buttons and focus](../decisions/20261213-buttons-and-focus.md#4-what-does-the-button-that-closes-a-form-say)). The form's "Remove" has no dots, and its screen reader name starts with the visible word ("Remove lovage" / "Verwijder lovage", its English name, else the Dutch one, `RemoveFormNamed`; [records 12 and 13](../decisions/20261218-admin-ingredients.md#12-what-does-the-ingredient-forms-remove-button-say)). The remove question keeps its order, "Remove" (or "Replace and remove") first and then "Keep it" ("Bewaren"; [record 6 of Buttons and focus](../decisions/20261213-buttons-and-focus.md#6-what-does-the-safe-button-of-a-delete-or-remove-question-say)).
- **Remove.** An ingredient nothing uses is deleted after a question. For one that is used, the page lists what uses it (recipes, with those of former members, variations, food rules, swaps) and needs a replacement from the catalogue. Without one the call is refused (`replaceWith` is `Required`). "+ Ingredient" adds a second field and so on, for a line that holds several ingredients ("zout en peper" becomes zout and peper), see [With several replacements](#with-several-replacements). An ingredient no recipe uses can still need one, when a frozen meal tick, a meal's guest rule, an At home row or the record of an earlier removal points at it: the usage answer says so (`needsReplacement`) and the page asks. After a refused remove the page asks the usage question again, so it shows what is true now. In the replacement field a word without a match shows "No ingredient matches.", and a pick is said.
- **Used in.** The edit form of an ingredient that recipes use has a folded block "Used in {n} recipes" under the fields. Open, it has one link per published recipe and draft of the admin's own, to `recipes/{id}?from=ingredients`, whose Back says "Ingredients". Other members' drafts are counted, not named. With 0 recipes there is no block.
- **Said.** After an add, a save or a remove, a hidden status region says "{name} added.", "{name} saved." or "{name} removed.".

## Focus on a phone

On a phone the form opens in a [sheet](sheets.md). The focus goes to what took the place of the button that was pressed ([record 15](../decisions/20261218-admin-ingredients.md#15-where-does-the-focus-go-on-a-phone-after-the-admins-actions)). A wide window keeps its own focus ([Wide layout](wide-layout.md)).

| Action | Focus goes to |
|---|---|
| Edit | the edit form's group (`tabindex="-1"`, named "Edit {name}") |
| Add ingredient | the add form's heading |
| The form's Remove | the question's "Keep it"; "Keep it" goes back to the row's Edit |
| A confirmed remove | the next row's Edit, else the row before, else the search field |
| A save that moves the row (checked and unchecked are two lists) | that row's Edit, where it is now; the search field when a search no longer shows the row (a renamed ingredient) |
| OK on the replaced notice (recipe page) | the recipe title (`tabindex="-1"`) |

`IngredientAdminRow` raises `OnSaved` and `OnRemoved` before `OnChanged`; `IngredientsPage` keeps the rows by id (`_rows`), picks the row from the order shown (the unchecked list, then the checked list) and hands the focus over after the reload (a save also at once). It does nothing while another form is open: the focus stays where the admin is typing. On a wide window the row keeps its own focus.

## What a remove moves

All in one transaction (`IngredientAdminOrchestrator.RemoveAsync`):

| What | What happens |
|---|---|
| Recipe lines, variation changes, contributed changes (also the "instead of" ingredient) | Point at the replacement. Two lines of one recipe with the same ingredient stay two lines |
| Steps | The old names and plurals, in both languages, become the replacement's in the same language, else in the other one |
| Food rules, group food rules, frozen-meal ticks, meals' [guest rules](guest-rules.md) | Move to the replacement. A member, group or meal that has a row for it already keeps that row |
| At home rows | Move to the replacement. Two rows of one list that then hold the same pack and tick become one, their counts added up |
| Swaps | Move behind the replacement's own. A duplicate, a swap of the replacement with itself, and any swap when the replacement is unchecked are dropped. Positions are numbered again |
| Recipes of former members | Move as well, without a note |
| Authors | One note for each author of a recipe or variation of their own, and for each member whose contributed variation uses it |
| The row | Deleted. `RemovedIngredients` keeps its id and normalized names and where it went |

Later, a save that names the removed id, or types a removed name again, gets the replacement (`RecipeOrchestrator.MapRemovedAsync`), so a typo never comes back, and the removed words in that save's steps become the replacement's name in the recipe's language (`RemovedWords`), so a published recipe still passes the coverage check. The replacement must be visible to that member. An admin add or change that gives a removed name deletes that name from its record.

### With several replacements

`replaceWith` is repeated, once per replacement. The rows above then differ:

- **Lines.** Each line becomes one line per replacement, in the same section and order. No amount or a pinch goes to each. Another amount can't be shared out, so the lines get none and it moves into the note ("1 tl").
- **Variation and contributed changes** move with the lines, which they point at by position. The recipe's `version` goes up, so an editor open on the old lines is refused as stale.
- **Steps** get all the names in place of the old one, joined by "en" or "and".
- **Rules and rows.** Food rules, group rules, frozen ticks, guest rules and At home rows are copied to each replacement. Swaps of the ingredient go: a swap is one for one.
- **Coverage.** When a published recipe or an author's variation would then have an ingredient that no step names, the remove is refused (`replaceWith`, `NeedsIngredientsInSteps`) and nothing changes. A contributed variation in that case is marked "Needs an update".
- **The removed name** keeps a `RemovedIngredients` row without a replacement. Typed again, the editor and the import split it ([Import from text](import-text.md#one-ingredient-line)).

## Unused ingredients go by themselves

`UnusedIngredientSweepService` runs 5 minutes after the start and then every 24 hours. It deletes every "Not checked" ingredient that nothing uses: no line or change of a recipe or contributed variation, no food rule, group rule, swap, frozen tick, guest rule or At home row. A checked ingredient always stays. The log says how many went, never which. It writes no `RemovedIngredients` row, so a later seed can add the name again; an older row that pointed at a deleted ingredient loses its replacement. A restored [older version](recipe-history.md) brings the name back.

## Offline copies and translations

A rename, a label change and a remove raise `ContentStamp` of every recipe that shows the ingredient, so the [offline copies](offline-recipes.md) load again. Only a [split into several](#with-several-replacements) also raises `Version` (a concurrency token). A rewritten step clears `TranslatedVersion` (recipe) or `TranslatedFor` (contribution), so the [translation sweep](translations.md) translates it again; a stored translation of the old text is ignored by its hash.

## The note for the author

`IngredientReplacements` holds a row per author, recipe and contribution: the old and new name in the recipe's language. `GET /api/v1/recipes/{id}` returns the caller's rows as `replacedIngredients` (`null` when there are none, and never another member's). The recipe page shows "The admin replaced X with Y in this recipe." under the description, with OK and Change. OK calls `DELETE /api/v1/recipes/{id}/replaced`, which deletes the caller's notes on that recipe, and moves the focus to the recipe title (`RecipeTitle.FocusAsync`; the notice's button is gone). While the app is offline OK is off, with the reason; Change stays on. Change opens the ingredients page of the editor, or the contributed variation's edit page. After OK the kept offline copy loses the notes too (`RecipeCopies.KeepClosedAsync`); a page that has a copy only because the API did not answer shows no note. A recipe or variation deleted later takes its notes with it (cascade). A member who leaves takes their notes with them ([Accounts](accounts.md#leaving), [record 16](../decisions/20261218-admin-ingredients.md#16-what-happens-to-a-members-notes-about-replaced-ingredients-when-they-leave)).

## API

All calls need the admin (403 for a member). A refusal is 400 with the field (`name`, `nameNl`, `nameEn`, `pluralNl`, `pluralEn`, `diet`, `allergens`, `nevoCode`, `gramsPerPiece`, `replaceWith`) and the rule; the log holds the rule names only.

| Call | Does |
|---|---|
| `GET /api/v1/admin/ingredients` | Every ingredient, unchecked first, then by name, with `recipes` |
| `GET /api/v1/admin/ingredients/{id}/usage` | `recipes`, `formerMemberRecipes`, `variations`, `foodRules`, `swaps`, `needsReplacement` (the remove needs a replacement: the same test as the remove call), `named` (the recipes of "Used in": id, name, language) |
| `GET /api/v1/admin/ingredients/nevo?q={text}` | Up to 20 NEVO foods whose Dutch or English name holds the text (2 characters at least) |
| `POST /api/v1/admin/ingredients` | Adds a checked ingredient (201) |
| `PUT /api/v1/admin/ingredients/{id}` | Changes it (200) |
| `DELETE /api/v1/admin/ingredients/{id}?replaceWith={id}&replaceWith={id}` | Removes it (204) |
| `DELETE /api/v1/recipes/{id}/replaced` | A member closes their notes on a recipe |

## Data

The migration `AddIngredientAdmin` adds `Ingredients.EditedByAdminAt` (empty for every row), `RemovedIngredients` and `IngredientReplacements`. It only adds ([Migrations](../migrations.md)); the release before it runs on the new schema, and a revert leaves the tables (`IngredientAdminMigrationTests`). What a later seed does with an edited row and a removed name: [Migrations](../migrations.md#rules), rule 5.

## Tests

`IngredientAdminApiTests`, `IngredientRemoveApiTests` (every row of the table above, the notes, the removed-name map), `IngredientSplitRemoveApiTests`, `IngredientUsedInApiTests`, `UnusedIngredientSweepTests`, `IngredientAdminMigrationTests`, `IngredientNutritionApiTests` (the nutrition fields and the search), `IngredientDraftTests`, `StepWordsTests`, `IngredientAdminRulesTests`. `UiTextTests`, `LoadingTests` and `ResourceFileTests` check the page's markup rules and its Dutch texts.

## Files

- `src/RSipe.App/Ingredients/`, `src/RSipe.App/Recipes/RecipeOrchestrator.Lines.cs`, `RemovedWords.cs`, `RecipeActivityOrchestrator.cs`, `RecipeEndpoints.cs`
- `src/RSipe.Lib/Ingredients/`, `src/RSipe.Lib/Recipes/StepWords.cs`, `RecipePaths.cs`, `RecipeDetails.cs`
- `src/RSipe.DAL/Entities/RemovedIngredient.cs`, `IngredientReplacement.cs`, `Ingredient.cs`, `NevoFood.cs`, `src/RSipe.DAL/Migrations/20261218123009_AddIngredientAdmin.cs`
- `src/RSipe.Client/Pages/IngredientsPage.razor`, `AccountPage.razor`, `RecipePage.razor`
- `src/RSipe.Client/Components/IngredientAdminRow.razor`, `IngredientAdminFields.razor`, `IngredientPick.razor`, `ReplacedNotice.razor`, `RecipeTitle.razor` (the focus after OK)
- `src/RSipe.Client/Services/IngredientAdminApi.cs`, `IngredientDraft.cs`, `RecipeApi.cs`, `WideScreen.cs` (the form's place, see [Wide layout](wide-layout.md))
- `src/RSipe.Client/Resources/IngredientStrings*.resx`, `src/RSipe.Client/wwwroot/css/variations-and-food-rules.css`, `src/RSipe.Client/wwwroot/css/editor-fields-and-notices.css` (`form-save`, `form-buttons-last`)
