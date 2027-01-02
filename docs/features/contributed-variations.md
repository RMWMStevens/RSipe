# Contributed variations

A member who is not a recipe's author can add a variation to it, such as "Vegan" or "Dairy free". Everyone who opens the recipe sees it in the picker, after the author's own, best rated first, with "by {name}". When the recipe breaks the reader's [food rules](food-rules.md) and no variation of the author's fits, the page opens a fitting contributed one on its own, the reader's own first; one marked "Needs an update" never opens on its own. The recipe list's mark and filter count the variation that opens ([The list's marks](food-rules-details.md#the-lists-marks)). Its creator changes or removes it, and so does the admin; the recipe's author can remove it. When the author edits the recipe in a way that breaks a variation, only its creator, the author and the admin see it until its creator (or the admin) saves it again.

A contributed variation is the same thing as an author's [variation](variations.md): a name, a code, changes to the ingredient lines and steps of its own. It follows the same rules, and the recipe page, cooking mode, print and the step timers treat it alike. These parts differ:

- It has its own tables, so the author's save never deletes it.
- It is addressed by its own number, `-{id}`, so the address, a timer, a kept cooking place and a [rating](ratings.md) keep pointing at it when variations come and go.
- The server checks it against the recipe on each save of the author's, and marks it when it no longer fits.

## Rights

| Who | Add | Change | Remove | Sees one that needs an update |
|---|---|---|---|---|
| A member, not the recipe's author | Yes, on a published recipe | Their own | Their own | Their own |
| The recipe's author | No (403): the author uses the editor | No (403) | Any on their recipe | Yes |
| The admin | Yes, as a member | Any | Any | Yes |

Anyone else who tries to change or remove a variation gets 403. The author removes without a message to the maker ([record 11 of Variations](../decisions/20261209-variations.md#11-may-an-author-remove-another-members-variation)). A draft is not visible to anyone but its author, so an add to it is 404, as for the recipe. The admin is the user with the role `Admin` (`Members.IsAdmin`).

## API

| Call | Does |
|---|---|
| `GET /api/v1/recipes/{id}` | Adds `contributedVariations` after `variations`, best rated first (the average of Would make again over the [ratings](ratings.md) given with the variation, one decimal, no rating counts as 3; then the most ratings; then the oldest): `id`, the variation (`name`, `code`, `changes`, `steps`), `creatorName` (`null` for a member who left: the app shows "former member"), `isMine`, `canManage` (change and remove), `canRemove` (also the recipe's author), `needsUpdate`, `language` and `problems` (empty unless the variation is marked and the caller may manage or remove it) |
| `POST /api/v1/recipes/{id}/variations` | Adds one. Answers 201 with the variation, or 429 over the [daily limit](recipes.md#daily-limits) |
| `PUT /api/v1/recipes/{id}/variations/{variationId}` | Replaces the name, code, language, changes and steps, and clears the mark |
| `DELETE /api/v1/recipes/{id}/variations/{variationId}` | Removes it. Answers 204 |
| `GET /api/v1/recipes/variations` | The caller's own contributed variations with their recipe's name, for the Account page |

An add or a save carries the `version` of the recipe it was made on. A different version is 409, and the app loads the recipe again. An add, a save or a remove does not change the recipe's version: only a change of the recipe itself does. They raise its `contentStamp` by one, in the same transaction, so a device knows its [offline copy](offline-recipes.md#the-sync) is old. The author's save and a contributor's add, save or remove run one after the other: each opens a transaction first, and SQLite takes its write lock when the transaction starts. A write that arrives during the author's save waits, then sees the recipe as the author left it. The author's save (`PUT /api/v1/recipes/{id}`) never sends or drops contributed variations.

Errors name their field under `variations[0]`, such as `variations[0].name` or `variations[0].changes[1].fromLine`, so the editor's components show them as they do for the author's. A recipe has at most 10 contributed variations (`variations`, `TooMany`).

## Rules

`RecipeRules.CheckContributed` applies the rules of an author's variation (a name of 1 to 60 characters on one line, a code of the list, at most 30 changes, each change names a line of the recipe and a line has at most one change, new lines and steps follow the line and step rules, which refuse a new ingredient's name with a gap, `...` or `…`), and at least one change or one step. Its texts hold no [link, email address or phone number](recipe-api.md#links-contact-details-and-invisible-characters), and invisible characters are taken out. The name must differ from every other variation of the recipe, the author's and the contributed ones, ignoring case and accents. Marked variations of other members count too, though only their creator, the recipe's author and the admin see them. The coverage check of the author's variations applies too: a save is refused while a step the variation shows leaves an ingredient unnamed (`variations[0].steps.ingredients`). The save body also stays within the [size budget](recipe-api.md#the-size-budget): over 1,000,000 bytes the server answers 400 with `recipe: TooBig`, and the page checks it first and shows the message at the top, as the editor does. A variation cannot reach it today (50 steps at most), so the check only guards a later change of the limits.

A new ingredient typed in a contributed variation follows the catalogue rule: others see it once the variation is saved, as for a published recipe's lines (`RecipeOrchestrator.VisibleIngredients`).

## Data

One migration, `AddContributedVariations`, adds three tables and changes no existing one, so the release before it keeps working on the new schema.

```mermaid
erDiagram
    Recipes ||--o{ ContributedVariations : has
    Users ||--o{ ContributedVariations : makes
    ContributedVariations ||--o{ ContributedVariationChanges : has
    ContributedVariations ||--o{ ContributedVariationSteps : has
    Ingredients ||--o{ ContributedVariationChanges : "is brought in or left by"
```

- `ContributedVariations.Language` (`nl` or `en`, added by `AddRecipeLanguage`) is the language its maker wrote it in. A save without one keeps the variation's language, else takes the recipe's. A new ingredient in the variation is saved in that language ([Recipe language](recipe-data.md#recipe-language)). It is empty for a variation made before the field existed.
- A variation is machine translated into the other language by the translation sweep (`ContributedVariations.TranslatedFor` is the `UpdatedAt` it was last translated for, `TranslationTriedAt` when the last try failed). A reader in the other language sees its name, steps and notes translated; the variation's own editor shows the original text, because the fit check works on it. See [Translations](translations.md).
- A change points at the recipe's line by position (`FromLine`), and a step at the recipe's step by position (`ReplacesStep` or `AfterStep`, -1 for before the first step), as the author's variations do.
- Each change also keeps a copy of the line it points at (`WasIngredientId`, `WasAmount`, `WasUnit`), and each step a copy of the step's text (`WasText`). The check below compares the recipe with these copies.
- Deleting the recipe deletes its contributed variations. A member who leaves keeps theirs: the row of the member stays, only the name and address go.

## Out of date

The author's save re-creates the recipe's lines and steps, so a position can point at another line afterwards. `ContributionRefresh.Run` runs on every save of the author's recipe, in the same save, and checks each contributed variation with `ContributedFit.Check`:

- A change whose copy is still at its position stays.
- A change whose copy is now at one other position, the only line with that ingredient, amount and unit, follows it: its position is updated.
- Else the change is bad, and keeps its position. So is a change that lands on a line another change of the variation already holds.
- A step is the same, by its text without outer spaces. Two steps that replace the same base step are checked as two changes are. "Before the first step" always fits.
- A variation with a bad change or step needs an update. So does one that now leaves an ingredient unnamed by the steps it shows (`VariationCoverage`), or whose added steps together with the recipe's now pass the limit of 50 steps.

The author's save never fails because of a contributed variation.

```mermaid
sequenceDiagram
    participant Author
    participant API
    participant Refresh as ContributionRefresh
    participant Creator
    participant Other as Other member

    Author->>API: PUT the recipe (RecipeOrchestrator.SaveAsync, lines and steps changed)
    API->>Refresh: Run(contributed variations, new lines, new steps)
    Refresh->>Refresh: ContributedFit.Check: keep, follow or mark
    API-->>Author: 200, the recipe
    Other->>API: GET the recipe
    API-->>Other: without a marked variation
    Creator->>API: GET the recipe
    API-->>Creator: with it, needsUpdate and problems
    Creator->>API: PUT the variation fixed
    API-->>Creator: 200, the mark is cleared
```

A marked variation is in the list only for its creator, the recipe's author and the admin. Its `problems` say which changes and steps no longer match, with the copy of the line or step they pointed at. A save by the creator or the admin that passes the rules on the current recipe clears the mark and takes new copies. Nothing else clears it: when the author puts a line back, the variation stays hidden from others until it is saved. Readers and the editor leave out the changes and steps named in `problems` (`ContributedVariation.Fitting`), because each would stand on whatever line or step holds its old position.

A contributed variation's edit does not change the recipe's version. So a cook's kept place (version, step) can be one line off after an edit of a variation the cook was in. It is not handled.

## The app

- **Picker:** after the author's variations come the contributed ones, best rated first (the reader's own stands at its place in that order, though the page opens it first). Each has its icon, its name, "by {name}" and, when marked, "Needs an update" (text, not colour). A member who is not the author sees "Add a variation" on a published recipe, also when the recipe has no variation yet. On a phone it is a row of the "+" menu; a wide screen shows it as a [direct action button](recipe-page.md#direct-actions-on-a-wide-screen). It leads to `recipes/{id}/variations/new` and keeps the page's `from` query. With a variation of their own picked (any, for the admin): "Edit" (read out with the variation's name) and "Remove variation" under the picker. The recipe's author has "Remove variation" only, on any contributed one. The remove asks first. After a remove the keyboard focus goes to the picked choice, "Original", or to the recipe's title when no variation is left, and a hidden status region says "{variation} removed.".
- **Language:** the first field of the page, "Language of the variation", is the same two-part switch with flags as page 1 of the [editor](recipe-editor.md#the-editor), Dutch or English, with no hint (`LanguageChoice`). It starts with the variation's own language, else the recipe's, else a guess from the recipe's text, else the app's, and it names the language of the variation's new ingredients.
- **Editor page** (`recipes/{id}/variations/new` and `recipes/{id}/variations/{variationId}/edit`): the variation parts of the author's editor on one page, `VariationsEditor` (name, code, changes; a change opens in a [sheet](sheets.md)) with the single-variation setting, then `VariationSteps`, and above the Save button the [list of missing ingredients](ingredient-coverage.md) (the coverage check; a save is refused while it has a name, and the line says "You can save once every ingredient is in a step."). The top row is the "‹ Back" [back button](navigation.md#the-back-button) and the page's title. The page holds the recipe's lines and steps in the order the server holds them, because the variation points at them by position (`ContributedDraft`). A marked variation opens with a notice and the list of what does not match. The catalogue-failure and `MakeItNotice` status regions sit between the draft-loading and editor conditionals, so they exist before their text changes and keep their original place above the editor; old state is cleared before the loading render. A hidden status paragraph above the page body carries the update notice's text while the notice is absent (empty), so a screen reader announces it when it appears; the visible notice has no live role of its own. A change or a step that does not match is left out of the editor, because its old position may now hold another line or step: the list names what it was made for and what it said, so its creator can add it again. Back and Close use `BackOrToAnyQuery` to return to the recipe page in that variation and keep its `from` query, so Back there still goes to the page the recipe was opened from. Save shows the recipe in place of the form's entry and of the recipe page before it, so the history holds the recipe once and Back leaves it ([History after a save](history-after-a-save.md#a-saved-contributed-variation)). An address that names a variation that is gone, hidden or not the member's says "You cannot change this variation."
- **Code check:** under the code choice, in the author's editor and here, a notice names the ingredients of the variation's result that the catalogue says do not fit the code, or that have no label for it (`VariationCodeCheck`). Vegan and Vegetarian look at the ingredient's diet, Gluten free and Dairy free at its gluten and milk allergen tags. Spicy and Other are not checked. The save still goes through, because an ingredient typed new has no labels until someone sets them. The notice is in a live region.
- **Admin replacement:** when the admin replaces or renames an ingredient a contributed variation uses, its changes and steps follow. After a replacement its creator gets the [note](admin-ingredients.md#the-note-for-the-author) on the recipe, with a "Change" link to this page. A creator who left gets none.
- **Account page:** "Your variations" lists the member's own, with the recipe's name, "Needs an update" where marked, and a link to the recipe at that variation.
- **Numbers:** a contributed variation's number is `-{id}`. The address, `TimerKey` and `CookingPlace` hold it as they hold the author's numbers; the stored texts (`CookingText`, `TimerText`) read a negative number (`RecipeVariations.TryParseNumber`). A number no variation has, or a marked one the viewer cannot see, opens the original.

## Not covered

- The share page (`/r/{code}`) shows the recipe as the author wrote it. The shopping list sums a contributed variation when it was shown at Add, found by its number; one that is gone or hidden as "Needs an update" falls back to the recipe as written ([Shopping list amounts](shopping-list-amounts.md#variations-and-swaps)). A recipe added from the week plan follows the food rules, so it can also read as a fitting contributed variation.
- A mail to the creator when a variation needs an update: the Account page and the picker say so.
- Search and filters on a contributed variation's ingredients, apart from the food rules' mark and filter.
- A contributed variation that the author's steps pushed over 50 steps: its creator, the recipe's author and the admin can still read it in full, and a timer or kept cooking place on step 51 or later is dropped when it loads again (the stored texts allow at most 50 steps). Saving the variation with fewer added steps clears the mark.

## Files

- `src/RSipe.Lib/Recipes/` (`ContributedVariation.cs`, `ContributedProblem.cs`, `ContributedVariationSave.cs`, `MyVariation.cs`, `ContributedFit.cs`, `ContributedFitResult.cs`, `FitChange.cs`, `FitStep.cs`, `BaseLineCopy.cs`, `CodeMisfit.cs`, `VariationCodeCheck.cs`, `RecipeRules.cs`, `RecipeRules.Variations.cs` (`CheckContributed`, `StepsFit`), `RecipeVariations.cs`, `RecipePaths.cs`, `RecipeDetails.cs`, `IngredientName.cs`), `src/RSipe.Lib/Food/FitVariation.cs`, `FitCandidate.cs`, `src/RSipe.Lib/Cooking/CookingText.cs`, `src/RSipe.Lib/Timers/TimerText.cs`, `src/RSipe.Lib/RSipeJsonContext.cs`
- `src/RSipe.DAL/Entities/Contribution.cs`, `ContributionChange.cs`, `ContributionStep.cs`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Migrations/20261210094352_AddContributedVariations.cs`
- `src/RSipe.App/Recipes/` (`ContributionOrchestrator.cs`, `ContributionMapper.cs`, `ContributionRefresh.cs`, `ContributionResult.cs`, `RecipeEndpoints.cs`, `RecipeOrchestrator.cs` with its partial files `RecipeOrchestrator.List.cs`, `.Fit.cs`, `.Lines.cs` and `.Save.cs`, `RecipeRatingOrchestrator.cs`, `RecipeVisibility.cs`, `RecipeMapping.cs`, `RecipeOutcome.cs`), `src/RSipe.App/Security/Members.cs`
- `src/RSipe.Client/Pages/ContributedVariationPage.razor`, `AccountPage.razor`, `RecipePage.razor` (the picked variation is in `RecipePage.Variations.cs`), `CookingPage.razor`, `src/RSipe.Client/Components/VariationPicker.razor`, `LanguageChoice.razor`, `RecipeAddMenu.razor` (the "Add a variation" row), `VariationCodeNotice.razor`, `VariationsEditor.razor`, `RecipeText.cs`, `src/RSipe.Client/Services/ContributedDraft.cs`, `RecipeApi.cs`, `RecipeDraft.cs`, `RecipeEditor.cs`, `src/RSipe.Client/Resources/Strings.resx` and `Strings.nl.resx`, `src/RSipe.Client/wwwroot/css/variations-and-food-rules.css` (the `.variation-by`, `.code-check` and `.variation-picker` rules for the button row, the remove question and the status line) and `src/RSipe.Client/wwwroot/css/account-shopping-and-groups.css` (the `.account-variations` block)
- `tests/RSipe.Lib.Tests/Recipes/` (`ContributedFitTests`, `ContributedRulesTests`, `VariationCodeCheckTests`, `RecipeVariationsTests`, `RecipeDetailsJsonTests`), `tests/RSipe.Lib.Tests/Cooking/CookingTextTests.cs`, `tests/RSipe.Lib.Tests/Timers/TimerTextTests.cs`, `tests/RSipe.App.Tests/` (`ContributedVariationApiTests`, `ContributedVariationOrderApiTests`, `ContributedVariationSaveApiTests`, `ContributedVariationRecipeSaveTests`, `Support/ContributedVariationApiBase.cs`, `Support/ContributedVariationApiKit.cs`, `ContributedVariationMigrationTests`, `ContributedDraftTests`, `RecipeTextVariationTests`, `RecipeAddMenuMarkupTests`, `VariationFitListTests`)
