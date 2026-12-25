# Recipe data

What a member sees and may change, and how a recipe is stored. A draft is seen only by its author; publishing shows it to every member. The recipe list is in [Recipes](recipes.md) and the recipe page in [Recipe page](recipe-page.md). The calls that read and write recipes, and the rules of a save, are in [Recipe API](recipe-api.md).

## Who sees and changes what

Every member sees every published recipe, and only its author changes it. The rules, with the test that holds each:

| What | Rule | Test |
|---|---|---|
| The list | Without `by`, every published recipe and the caller's own drafts (an app version cached on a phone asks this). `by=home`: the caller's own recipes, the ones they pinned or added and the published ones of members who share a [group](groups.md#the-lists) with the caller. `by=others`: the published recipes of members who share none | `RecipeApiTests.List_ShowsPublishedRecipesAndOwnDraftsNewestFirst`, `SearchFilterApiTests` |
| A recipe | Any published recipe; someone else's draft is 404 | `Get_PublishedRecipe_OthersSeeItButNotAsTheirs`, `Get_SomeoneElsesDraft_Returns404` |
| Save, publish, delete | Only the author: 403 for a published recipe of someone else, 404 for their draft. The admin may also delete a published one | `OtherUser_CantSavePublishOrDeletePublishedRecipe`, `OtherUser_SomeoneElsesDraft_GetsNotFoundForEveryChange`, `Delete_TheAdmin_RemovesAnotherMembersPublishedRecipe_ButNotTheirDraft` |
| History and restore | Only the author: 403 for a published recipe of someone else, 404 for their draft, the admin too ([Recipe history](recipe-history.md#calls)) | `RecipeHistoryRestoreTests.OnlyTheAuthor_ReadsAndRestores` |
| The catalogue | Ingredients with checked labels (the seed list counts as checked), the ingredients of any published recipe (also those a [contributed variation](contributed-variations.md#rules) brings in), and those of the caller's own recipes. A new ingredient typed in someone else's draft is hidden until a published recipe uses it, and a deleted draft takes it out of sight again. A new name that matches a hidden ingredient reuses its row: only the name is shared, never the draft. A save that names a hidden ingredient by id gets `UnknownValue`, the same as an id that does not exist | `Ingredients_NewOneInADraft_IsHiddenFromOthersUntilAPublishedRecipeUsesIt`, `Create_HiddenIngredientId_Returns400ForOthersButNotForTheAuthor` |
| Search engines | `noindex` on every path except `/` ([Security headers](security-headers.md)) | `LandingPageTests.OtherPath_HasNoIndex` |

These hold with the Development sign-in and with login sessions alike (`SessionTests`). A member who leaves keeps their published recipes and the variations they added as "former member" and loses their drafts ([Accounts](accounts.md#leaving)).

On a shared device the app also keeps nothing of the last member when the next one signs in: at every end of a session it forgets the recipe list (it holds drafts), drops the editor's working copy and removes the step timers, the places kept by cooking mode, the shopping list and the kept [At home](at-home.md) list ([Accounts](accounts.md#the-app)); the browser's own cache of the [photos](photos.md#security-and-privacy) is emptied only by a sign-out or leaving. Text typed in the editor and not saved is lost then; a session ends mid-edit only when it ends in another tab or window of the same browser ("Sign out" clears the one session cookie), on another device ("Sign out on all devices"), by a removal by the admin, after 180 days without use, or a year after the sign-in.

## Data

The migration `AddRecipes` adds the tables, and later migrations add to them ([Migrations so far](../migrations.md#migrations-so-far); the rules every migration follows are in [Migrations](../migrations.md)). Each only adds, so the release before it keeps working on the new schema.

```mermaid
erDiagram
    Users ||--o{ Recipes : "is the author of"
    Recipes ||--o{ RecipeIngredients : has
    Recipes ||--o{ Steps : has
    Recipes ||--o{ RecipePhotos : "has at most two"
    Recipes ||--o| RecipeOrigins : "is a copy"
    Recipes ||--o{ RecipeRevisions : "has older versions"
    Ingredients ||--o{ RecipeIngredients : "is used in"
    Users {
        int Id
        string DisplayName "empty: former member"
    }
    Recipes {
        int Id
        string Name
        string NameNormalized
        string Description
        int Types "flags"
        int Seasons "flags, 0: none"
        int Style "0: none, 1: easy, 2: fancy"
        int Spice "0: none, 1 to 4: not spicy to hot"
        int YieldAmount
        int YieldUnit "people, pieces, tins"
        int ReadyInMinutes
        int StepLayout "prep first, one list"
        int SourceKind "own, website, product, copied"
        string SourceName
        string SourceBrand
        string SourceLink
        string SourceBarcode "product source only, an EAN-8 or EAN-13"
        int AuthorId
        guid CreateKey "from the device, against a double create"
        int OlderViews "views older than 12 months"
        int RatingCount "number of ratings"
        int RatingSum "sum of their Would make again stars"
        datetime CreatedAt
        datetime UpdatedAt
        datetime ContentChangedAt "last change of what the recipe says; empty: UpdatedAt counts"
        datetime PublishedAt "empty: draft"
        int Version "concurrency token"
        int ContentStamp "photo, contributed variation and translation correction changes"
        string Language "nl or en; empty: not set yet"
    }
    RecipeIngredients {
        int Position
        decimal Amount "empty: none"
        int Unit
        int IngredientId
        string Section
        string Note
        bool DontScale
    }
    Steps {
        int Position
        string Text
        int DurationMinutes
        bool IsPrep
    }
    ProductTimes {
        string Barcode "unique, the stored form"
        int CookingMinutes "1 to 600, shared by every member"
        string Name "typed for a box Open Food Facts does not know"
        datetime UpdatedAt
    }
    Ingredients {
        int Id
        string NameNl
        string PluralNl
        string NameEn
        string PluralEn
        string NameNlNormalized "unique"
        string NameEnNormalized "unique"
        int Diet "empty: unknown"
        int Allergens "flags, empty: unknown"
        int DaysFresh "empty: no value, never warns"
        int Section "supermarket section"
        bool IsStaple
        bool LabelsVerified
        int GramsPerCup "empty: unknown, for the import and nutrition"
        int NevoCode "empty: no NEVO food"
        decimal GramsPerPiece "empty: unknown"
        int PackAmount "empty: not sold in fixed packs"
        int PackUnit "g, ml or piece; set with PackAmount"
        string ShortNames "words of both languages split by semicolon, empty: none"
    }
```

- **Normalized names:** lower case, accents removed, spaces trimmed and collapsed, by `TextNormalizer` in `RSipe.Lib`: "Crème fraîche" becomes "creme fraiche". Combining accents (an "e" plus a separate accent mark, as some pasted text has) and invisible characters (a zero-width space, a soft hyphen) are dropped. It uses a table of its own, not Unicode normalization, so the server and the browser (which has no culture data) give the same result. An ingredient's normalized names are unique per language.
- **Enums** are stored as numbers: a value keeps its number for good. The API writes them as names.
- **Style and spice** (`Recipes.Style`, `Recipes.Spice`, migration `AddRecipeStyleAndSpice`) are the author's optional picks: style 0 none, 1 easy, 2 fancy; spice 0 none, 1 not spicy, 2 mild, 3 medium, 4 hot. A save without the field keeps the stored value (`RecipeSave` holds both nullable), so an older app does not clear them. `RecipeDetails` and `RecipeSummary` send them (left out at 0), the device's list copy carries them (`RecipeListText` v9), a [copy](copy-a-recipe.md) keeps both, and [version history](recipe-history.md) names a change "style" or "spice level".
- **Units:** g, kg, ml, l, tablespoon, teaspoon, pieces, pinch, and no unit.

## Recipe language

A recipe has a language, Dutch or English (`Recipes.Language`: `nl` or `en`), that its author sets: on page 1 of the [editor](recipe-editor.md#the-editor) and on the [import page](import.md#what-the-user-sees). A recipe saved before the field existed has none until its next save: the editor then starts with a guess from its text (`RecipeLanguages.Guess`, which gives no guess for a text with French words), else the app's language. A [contributed variation](contributed-variations.md#data) has a language of its own (`ContributedVariations.Language`), which starts as its recipe's. The language is also the one a recipe is [machine translated](translations.md) from: a recipe with none is not translated, and a save that changes it deletes the recipe's stored translations.

- **The API** carries it as `language` in the save and in the recipe (and the contributed variation's save and answer). A value other than `nl` or `en` gets 400 `language`. A save without it (a client from before the field) keeps the stored language. A new ingredient then takes the stored language, or the language its own line names (`newIngredientLanguage`) when the recipe has none.
- **A new ingredient's name** is saved in the slot of the recipe's language (the variation's, for a contributed variation), not of the language of the app it was typed in. A name that equals an existing ingredient's name in either language reuses that ingredient, as before.
- **A name in the wrong slot moves.** A member-added ingredient has one name (a name made by the [translation sweep](translations.md) does not count as a name). When a save of a recipe uses one whose name sits in the other slot than the recipe's language, the name moves to the recipe's slot and replaces a machine-made name there (`RecipeOrchestrator.MoveMisfiledNamesAsync`). It stays when another recipe, variation or contributed variation uses the ingredient, because the slot may be right there, or when another ingredient already has that name in the slot. An ingredient with two names, the seed list, and an ingredient the admin changed (`EditedByAdminAt`) never move. Nothing moves in bulk: a recipe without a language moves its names when it is saved with one.

```mermaid
flowchart TD
    Save["Save of a recipe with a language"] --> One{"Ingredient added by a member, with one name (not counting a machine-made one)?"}
    One -->|no| Keep["Stays"]
    One -->|yes| Slot{"Name in the other slot than the recipe's language?"}
    Slot -->|no| Keep
    Slot -->|yes| Used{"Used by another recipe, variation or contributed variation, or the name is taken in the slot?"}
    Used -->|yes| Keep
    Used -->|no| Move["Name moves to the recipe's slot"]
```

## Development sign-in

Local runs and tests can sign in without a mail: the cookie `rsipe-dev-user` names a synthetic user, and every call with it acts as that user, who is added on first use. The user's stored role is in the claims, as for a session, so a row set to Admin may use the admin calls. `GET /api/v1/dev/sign-in?name=Mia` sets the cookie (default name "Test cook") and opens the app; `GET /api/v1/dev/sign-out` clears it. The cookie is `HttpOnly`, `SameSite=Strict` and sent only to `/api`. Only the Development and Testing environments have it; with the [login](login.md#the-switch) on as well, a call with this cookie uses the Development sign-in and any other call the session. In Production neither the scheme nor these paths exist. A published build holds none of it in any environment: `publish-app.sh` passes `DevelopmentTools=false`, which also leaves out the mail sender that writes codes to the log (`RSipe.App.csproj`). The server's unit sets Production (`deploy/rsipe-com.service`). Tests sign in with `CreateClientFor(name)` (`Support/FactoryClients.cs`), on an `AppFactory` or a factory made from it.

## Seed list

Where the seed values come from, with each licence where there is one: `src/RSipe.DAL/Seed/README.md` ([Licence notices](licence-notices.md)).

The catalogue starts with 206 ingredients of everyday Dutch home cooking, from `src/RSipe.DAL/Seed/20261208-ingredients.csv`, which GitHub shows as a table: names and plurals in Dutch and English, diet (vegan, vegetarian, fish, meat), the 14 allergens of Regulation (EU) No 1169/2011 Annex II, the supermarket section and staple. Days fresh is filled later, by the days-fresh file below. The migration reads the file from the DAL assembly (`IngredientSeed`), so the bundle needs no extra file, and marks the labels as verified. The file never changes once it ships, because a new database runs the same migration: a later change comes as a new file and a new migration that never overwrites a label someone changed. The [admin's ingredient page](admin-ingredients.md) edits and removes these rows in the database only, so the first real catalogue clean-up is done there after go-live, and a later seed skips what the admin touched ([Migrations](../migrations.md#rules), rule 5). A seed of a column the admin cannot edit (such as days fresh) fills an edited row too. `IngredientSeedTests` checks every value, both names on every row, no name twice after normalizing (across both columns, since the server matches a new name against both), and plurals in pairs. It also pins the file's SHA-256, so an edit fails with a message to add a new file instead. The file holds no commas or quotes inside a field: `SeedCsv.Parse`, which reads every seed file but NEVO's foods (`NevoFoodSeed`, split on `|`), splits on commas only and refuses a quote. The migration `AddIngredientSwaps` adds 18 plant ingredients from a second file, `20261215-plant-ingredients.csv`, and the [swaps](swaps.md#data-and-api) between ingredients.

**Dutch kitchen ingredients.** The migration `AddDutchIngredients` adds 265 ingredients (538 in all, with the 273 before it) and changes older ones, from seven `20261222-*.csv` files: the rows (`-dutch-ingredients`), their NEVO links (`-dutch-links`), pack sizes of the new rows (`-dutch-pack-sizes`), and weights per piece, grams per cup and search words for new and older rows (`-dutch-grams-per-piece`, `-dutch-grams-per-cup`, `-dutch-short-names`; a list of search words replaces the row's old one). The migration `UseUsdaValues` keeps the Dutch file's cup weight, empties the others and writes USDA's ([Grams per cup](import-text.md#grams-per-cup)). `20261222-label-changes.csv` (`name_en,diet,allergens,reason`, `LabelChangeSeed`) corrects the labels of 13 older rows, for example parmesan, which is made with calf rennet and so is not vegetarian. A label that no source confirms is labelled on the cautious side. The migration inserts like `AddNevoAdditions`: a typed row with the same name is taken over, the admin's edits and removals stay. It also raises the `ContentStamp` of the recipes whose ingredients change (`RecipeStamps`), so offline copies load them again. `DutchIngredientsTests` pins the seven files and checks that every word that found an ingredient before still finds it (a few moved to a new row of their own). The new rows have no days fresh.

**Pack sizes.** `20261215-pack-sizes.csv` (`name_en,pack,unit,source`) gives an ingredient sold in fixed packs the content of one pack of Albert Heijn's own brand (else of a brand Albert Heijn sells), in g, ml or pieces, for the [shopping list amounts](shopping-list-amounts.md#packs). Loose produce and meat by weight have none. The plant ingredients of `20261215-plant-ingredients.csv` get theirs from `20261217-plant-pack-sizes.csv` (migration `AddPlantPackSizes`, [Swaps](swaps.md#data-and-api)); five of them have none. Each row's source names the product and how it was checked. The migration `AddPackSizes` reads it (`PackSizeSeed`), and both files never change once they ship (`PackSizeSeedTests` and `PlantPackSizeSeedTests` pin their SHA-256): a later change is a new file and migration. No page edits a pack size.

**Days fresh.** `Ingredients.DaysFresh` is the days after the day of buying that a perishable ingredient keeps, unopened and stored as advised (0 = use the buying day), for the [week plan's freshness warning](week-plan.md#the-freshness-warning). Two files (`name_en,days_fresh,source`, read by `DaysFreshSeed`) fill it by normalized English name. No schema changes: the column exists since `AddRecipes`.

- `20261222-usda-days-fresh.csv` (migration `UseUsdaValues`): values from [USDA FoodKeeper](https://catalog.data.gov/dataset/fsis-foodkeeper-data) data version 128. Each is the shortest end of the advised time, in the storage place that keeps longest, in days (a week is 7, a month 30), minus 1. The source names the FoodKeeper product.
- `20261219-days-fresh.csv` (migration `AddDaysFresh`): RSipe's own values, each marked "Not checked online".

An ingredient in neither file has no value and never warns. That includes one FoodKeeper gives no number for (tomato), one it has no row for (shallot, fennel, chicory, endive, lamb's lettuce, soup vegetables, baguette) and one that keeps over the 60-day cap (parmesan, pumpkin, breadcrumbs). `UseUsdaValues` removes every other stored value. Neither file changes once it ships (`DaysFreshSeedTests` pins their SHA-256), and no page edits a value.

**Nutrition.** An ingredient can link to a NEVO food (`NevoCode`) and have a weight per piece (`GramsPerPiece`); the foods are in the table `NevoFoods`. The seed files and the migrations `AddNutrition`, `FixNevoLinks` and `AddNevoAdditions` (49 more common foods, from `20261219-nevo-additions.csv`) are in [Nutrition](nutrition.md#where-the-values-come-from); the admin sets both fields on the [ingredients page](admin-ingredients.md).

## Files

- `src/RSipe.DAL/Seed/LabelChangeSeed.cs`, `LabelChangeSeedRow.cs`, `RecipeStamps.cs`, the seven `20261222-*.csv` files, `Migrations/*_AddDutchIngredients.cs`, `tests/RSipe.App.Tests/DutchIngredientsTests.cs`
- `src/RSipe.DAL/Entities/`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Seed/`, `src/RSipe.DAL/Migrations/20261208041948_AddRecipes.cs`, `src/RSipe.DAL/Migrations/20261214084507_AddRecipeLanguage.cs`, `src/RSipe.DAL/Migrations/20261215232801_AddPackSizes.cs`, `src/RSipe.DAL/Migrations/20261217222704_AddPlantPackSizes.cs`, `src/RSipe.DAL/Migrations/20261219164937_AddDaysFresh.cs`, `src/RSipe.DAL/Seed/DaysFreshSeed.cs`, `src/RSipe.DAL/Seed/20261219-days-fresh.csv`, `src/RSipe.DAL/Seed/20261222-usda-days-fresh.csv`, `src/RSipe.DAL/Migrations/20261222222504_UseUsdaValues.cs`, `src/RSipe.Lib/Recipes/PackSize.cs`, `tests/RSipe.App.Tests/PackSizeSeedTests.cs`, `tests/RSipe.App.Tests/PlantPackSizeSeedTests.cs`, `tests/RSipe.App.Tests/DaysFreshSeedTests.cs`, `tests/RSipe.App.Tests/DaysFreshMigrationTests.cs`
- `src/RSipe.Lib/Recipes/RecipeLanguages.cs` (the codes, the page's tag, the guess from a text)
- `src/RSipe.App/Recipes/RecipeOrchestrator.Lines.cs` (`MapRemovedAsync`: a removed id or name in a save becomes the replacement, see [Admin ingredients](admin-ingredients.md#what-a-remove-moves))
- `tests/RSipe.Lib.Tests/Recipes/RecipeLanguagesTests.cs`
- `src/RSipe.App/Recipes/` (see also [Recipe API](recipe-api.md#files)), `src/RSipe.App/Security/DevelopmentSignIn.cs`, `src/RSipe.App/Security/DevelopmentSignInHandler.cs`, `src/RSipe.App/RSipe.App.csproj`, `.github/scripts/publish-app.sh`, `src/RSipe.App/Security/Members.cs`
- `tests/RSipe.App.Tests/RecipeApiTests.cs`, `RecipeCreateApiTests.cs`, `RecipeIngredientsApiTests.cs`, `RecipeSaveApiTests.cs`, `RecipePublishApiTests.cs` and `Support/RecipeApiKit.cs`, `tests/RSipe.App.Tests/IngredientSeedTests.cs`, `tests/RSipe.App.Tests/LandingPageTests.cs`, `tests/RSipe.App.Tests/Support/AppFactory.cs`, `tests/RSipe.App.Tests/Support/FactoryClients.cs`
