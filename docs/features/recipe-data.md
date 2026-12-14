# Recipe data and API

What a member sees and may change, how a recipe is stored, and the calls that read and write it. A draft is seen only by its author; publishing shows it to every member. The recipe list and the recipe page are in [Recipes](recipes.md).

## Who sees and changes what

Every member sees every published recipe, and only its author changes it. The rules, with the test that holds each:

| What | Rule | Test |
|---|---|---|
| The list | Without `by`, every published recipe and the caller's own drafts (an app version cached on a phone asks this). `by=home`: the caller's own recipes, the ones they pinned and the published ones of members who share a [group](groups.md#the-lists) with the caller. `by=others`: the published recipes of members who share none | `RecipeApiTests.List_ShowsPublishedRecipesAndOwnDraftsNewestFirst`, `SearchApiTests` |
| A recipe | Any published recipe; someone else's draft is 404 | `Get_PublishedRecipe_OthersSeeItButNotAsTheirs`, `Get_SomeoneElsesDraft_Returns404` |
| Save, publish, delete | Only the author: 403 for a published recipe of someone else, 404 for their draft | `OtherUser_CantSavePublishOrDeletePublishedRecipe`, `OtherUser_SomeoneElsesDraft_GetsNotFoundForEveryChange` |
| The catalogue | Ingredients with checked labels (the seed list counts as checked), the ingredients of any published recipe (also those a [contributed variation](contributed-variations.md#rules) brings in), and those of the caller's own recipes. A new ingredient typed in someone else's draft is hidden until a published recipe uses it, and a deleted draft takes it out of sight again. A new name that matches a hidden ingredient reuses its row: only the name is shared, never the draft. A save that names a hidden ingredient by id gets `UnknownValue`, the same as an id that does not exist | `Ingredients_NewOneInADraft_IsHiddenFromOthersUntilAPublishedRecipeUsesIt`, `Create_HiddenIngredientId_Returns400ForOthersButNotForTheAuthor` |
| Search engines | `noindex` on every path except `/` ([Security headers](security-headers.md)) | `LandingPageTests.OtherPath_HasNoIndex` |

These hold with the Development sign-in and with login sessions alike (`SessionTests`). A member who leaves keeps their published recipes and the variations they added as "former member" and loses their drafts ([Accounts](accounts.md#leaving)).

On a shared device the app also keeps nothing of the last member when the next one signs in: at every end of a session it forgets the recipe list (it holds drafts), drops the editor's working copy and removes the step timers, the places kept by cooking mode and the shopping list ([Accounts](accounts.md#the-app)); the browser's own cache of the [photos](photos.md#security-and-privacy) stays. Text typed in the editor and not saved is lost then; a session ends mid-edit only when it ends in another tab or window of the same browser ("Sign out" clears the one session cookie), on another device ("Sign out on all devices"), by a removal by the admin, or after 180 days without use.

## Data

The migration `AddRecipes` adds the tables, and later migrations add to them (`AddGramsPerCup`, `AddIngredientShortNames`, `AddRecipePhotos`, `AddRecipeViewsAndPins`, `AddRecipeLanguage`, `AddRecipeTranslations`, `AddRecipeContentStamp`; the rules every migration follows are in [Migrations](../migrations.md)). Each only adds, so the release before it keeps working on the new schema.

```mermaid
erDiagram
    Users ||--o{ Recipes : "is the author of"
    Recipes ||--o{ RecipeIngredients : has
    Recipes ||--o{ Steps : has
    Recipes ||--o{ RecipePhotos : "has at most two"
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
        int YieldAmount
        int YieldUnit "people, pieces, tins"
        int ReadyInMinutes
        int StepLayout "prep first, one list"
        int SourceKind "own, website, product, copied"
        string SourceName
        string SourceBrand
        string SourceLink
        int AuthorId
        datetime CreatedAt
        datetime UpdatedAt
        datetime PublishedAt "empty: draft"
        int Version "concurrency token"
        int ContentStamp "photo and contributed variation changes"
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
        int DaysFresh
        int Section "supermarket section"
        bool IsStaple
        bool LabelsVerified
        int GramsPerCup "empty: unknown, only the import uses it"
        string ShortNames "words of both languages split by semicolon, empty: none"
    }
```

- **Normalized names:** lower case, accents removed, spaces trimmed and collapsed, by `TextNormalizer` in `RSipe.Lib`: "Crème fraîche" becomes "creme fraiche". Combining accents (an "e" plus a separate accent mark, as some pasted text has) and invisible characters (a zero-width space, a soft hyphen) are dropped. It uses a table of its own, not Unicode normalization, so the server and the browser (which has no culture data) give the same result. An ingredient's normalized names are unique per language.
- **Enums** are stored as numbers: a value keeps its number for good. The API writes them as names.
- **Units:** g, kg, ml, l, tablespoon, teaspoon, pieces, pinch, and no unit.

## Recipe language

A recipe has a language, Dutch or English (`Recipes.Language`: `nl` or `en`), that its author sets: on page 1 of the [editor](recipe-editor.md#the-editor) and on the [import page](import.md#what-the-user-sees). A recipe saved before the field existed has none until its next save: the editor then starts with a guess from its text (`RecipeLanguages.Guess`, which gives no guess for a text with French words), else the app's language. A [contributed variation](contributed-variations.md#data) has a language of its own (`ContributedVariations.Language`), which starts as its recipe's. The language is also the one a recipe is [machine translated](translations.md) from: a recipe with none is not translated, and a save that changes it deletes the recipe's stored translations.

- **The API** carries it as `language` in the save and in the recipe (and the contributed variation's save and answer). A value other than `nl` or `en` gets 400 `language`. A save without it (a client from before the field) keeps the stored language. A new ingredient then takes the stored language, or the language its own line names (`newIngredientLanguage`) when the recipe has none.
- **A new ingredient's name** is saved in the slot of the recipe's language (the variation's, for a contributed variation), not of the language of the app it was typed in. A name that equals an existing ingredient's name in either language reuses that ingredient, as before.
- **A name in the wrong slot moves.** A member-added ingredient has one name (a name made by the [translation sweep](translations.md) does not count as a name). When a save of a recipe uses one whose name sits in the other slot than the recipe's language, the name moves to the recipe's slot and replaces a machine-made name there (`RecipeOrchestrator.MoveMisfiledNamesAsync`). It stays when another recipe, variation or contributed variation uses the ingredient, because the slot may be right there, or when another ingredient already has that name in the slot. An ingredient with two names, and the seed list, never move. Nothing moves in bulk: a recipe without a language moves its names when it is saved with one.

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

## API

Every call needs a signed-in member: without one it answers 401. Errors are JSON ProblemDetails.

| Call | Answer |
|---|---|
| `GET /api/v1/recipes` | The list, newest first, with only what the list shows, also when it was listed, its views, when the caller last opened it and when the caller pinned it ([Pins and views](pins-and-views.md)). Without `by` it holds every published recipe and the caller's drafts; `by=home` holds the caller's own recipes, the ones they pinned and the published ones of members who share a [group](groups.md#the-lists) with them (the start screen), and `by=others` the published recipes of members who share no group with them (the [Find page](find.md)). Optional parameters `q`, `by`, `types`, `ready`, `readymin`, `with`, `without` and `fits` search and filter it, see [Search and filters](search.md#api); a bad one gives 400. A summary has `breaksRules`, see [Food rules](food-rules.md#api), and `version` and `contentStamp`, which the device compares with its [offline copies](offline-recipes.md#the-sync) (the stamp goes up with each photo and contributed variation change, the version with each save) |
| `GET /api/v1/recipes/cooks` | The members the Cook filter of the [Find page](find.md) offers: id and name, without the members of the caller's [groups](groups.md#the-lists) |
| `GET /api/v1/recipes/{id}` | The whole recipe, or 404 for someone else's draft |
| `POST /api/v1/recipes` | Creates a draft for the caller: 201 with the recipe |
| `PUT /api/v1/recipes/{id}` | Saves the whole recipe: 200 with it, its `version` one higher |
| `POST /api/v1/recipes/{id}/publish` | Publishes: 200 with the recipe; again on a published recipe changes nothing |
| `DELETE /api/v1/recipes/{id}` | Deletes: 204 |
| `GET /api/v1/ingredients` | The catalogue for the ingredient picker: id, names, short words, diet and allergens (`null` when not known), as [Who sees and changes what](#who-sees-and-changes-what) says |
| `POST /api/v1/recipes/{id}/views`, `PUT` and `DELETE /api/v1/recipes/{id}/pin` | Count a view, pin and unpin for the caller, see [Pins and views](pins-and-views.md#api). `GET /api/v1/recipes/{id}` has `isPinned` |
| `/api/v1/recipes/{id}/share` | The recipe's share link, see [Share links](share-links.md#api) |
| `/api/v1/recipes/{id}/variations`, `/api/v1/recipes/variations` | Variations other members add to a recipe, and a member's own list, see [Contributed variations](contributed-variations.md#api) |
| `/api/v1/recipes/{id}/photos/…` | The recipe's photos: `PUT` and `DELETE` on `…/photos/dish` and `…/photos/box`, `GET` on `…/photos/{name}`, see [Photos](photos.md#on-the-server). `GET /api/v1/recipes/{id}` has `dishPhoto` and `boxPhoto` (name and sizes, or `null`), and the list has `photoName` |
| `GET /api/v1/ingredients/grams-per-cup`, `POST /api/v1/import/link` | For the recipe import: see [Recipe import](import.md) |

- **Rights:** only the author saves, publishes or deletes (403 for others; 404 when it is someone else's draft). A group filter, `RequireMemberFilter`, answers 401 for every call in the group, so a new endpoint can't forget it. `JsonOnlyFilter` answers 415 to a body that is not JSON (see [Security headers](security-headers.md#calls-from-other-sites)); the photo upload is the one other body, with a content type of its own.
- **Layers:** `RecipeEndpoints` reads the body, calls `RecipeOrchestrator` (or `ContributionOrchestrator` for a contributed variation, see [Contributed variations](contributed-variations.md#api)) and turns its outcome into a status code. `RecipeOrchestrator` holds the rights, the rules, the stale check and the ingredient lookup, and reads and writes through `RSipeDbContext`. The body of a create or a save is limited to 1 MiB, by the app (`Program.cs`) and by Apache. The rules for the text of a recipe do not add up to that limit: a recipe with 10 variations that each hold 50 steps of 2000 characters is over it, and a save of it is refused with 413 before the rules run. Real recipes are a few KB, so the limit and the rules are left as they are.
- **A save** sends the whole recipe with the `version` it started from. An older version gets 409; two saves at once run one after the other (each opens a write transaction first), and the second gets 409 from the version check. A line names a catalogue ingredient by id, or a new one by name: the server reuses an ingredient with the same normalized name in either language, else saves the name in the [recipe's language](#recipe-language).
- **Logging:** a refused or rejected call logs the recipe id, the action and the broken rules, never who called: a warning for 403 and 400, Information for 404 and 409. A call without a member logs its route template at Information, because every start of the app without a signed-in member makes one.
- **Rules** (`RecipeRules`, the same in the editor): name 1 to 120 characters on one line (a required name, source name, brand or new ingredient name that is empty after normalizing, such as one of only zero-width spaces, soft hyphens or loose accent marks, counts as empty); description at most 2000; at most 100 lines and 50 steps; step text 1 to 2000; amount above 0 and at most 100000; step duration 0 to 1440 minutes; ready-in 0 to 10080; yield 1 to 1000; a website source needs a name and a link, a product source a brand; a link is at most 500 characters and starts with `https://` or `http://`; section at most 60, note 200, a new ingredient's name 80, source name and brand 120. A 400 lists the broken rules per field, such as `{"errors": {"sourceLink": ["LinkNotWeb"]}}`; the client shows its own text for each.
- **Publishing** also needs at least one type, one ingredient and one step, and every ingredient named in a step (`steps.ingredients`, `NeedsIngredientsInSteps`: see [Ingredient coverage](recipe-editor.md#ingredient-coverage)). A published recipe keeps to that on every save.

```mermaid
sequenceDiagram
    actor Cook
    participant Editor as Editor (Blazor)
    participant API as /api/v1/recipes
    participant DB as SQLite
    Cook->>Editor: Next on page 1
    Editor->>Editor: RecipeRules.CheckSave
    Editor->>API: POST the recipe
    API->>DB: Insert, version 1
    API-->>Editor: 201, id and version
    Cook->>Editor: Publish on page 3
    Editor->>Editor: RecipeRules.CheckPublish and CheckCoverage
    Editor->>API: PUT the recipe, version 1
    API->>DB: Update where version = 1
    API-->>Editor: 200, version 2
    Editor->>API: POST /publish
    API-->>Editor: 200, published, version 3
```

## Development sign-in

Local runs and tests can sign in without a mail: the cookie `rsipe-dev-user` names a synthetic user, and every call with it acts as that user, who is added on first use. `GET /api/v1/dev/sign-in?name=Mia` sets the cookie (default name "Test cook") and opens the app; `GET /api/v1/dev/sign-out` clears it. The cookie is `HttpOnly`, `SameSite=Strict` and sent only to `/api`. Only the Development and Testing environments have it; with the [login](login.md#the-switch) on as well, a call with this cookie uses the Development sign-in and any other call the session. In Production neither the scheme nor these paths exist. The server's unit sets Production (`deploy/rsipe-com.service`). Tests sign in with `CreateClientFor(name)` (`Support/FactoryClients.cs`), on an `AppFactory` or a factory made from it.

## Seed list

The catalogue starts with 206 ingredients of everyday Dutch home cooking, from `src/RSipe.DAL/Seed/20261208-ingredients.csv`, which GitHub shows as a table: names and plurals in Dutch and English, diet (vegan, vegetarian, fish, meat), the 14 allergens of Regulation (EU) No 1169/2011 Annex II, the supermarket section and staple. Days fresh stays empty. The migration reads the file from the DAL assembly (`IngredientSeed`), so the bundle needs no extra file, and marks the labels as verified. The file never changes once it ships, because a new database runs the same migration: a later change comes as a new file and a new migration that never overwrites a label someone changed. `IngredientSeedTests` checks every value, both names on every row, no name twice after normalizing (across both columns, since the server matches a new name against both), and plurals in pairs. It also pins the file's SHA-256, so an edit fails with a message to add a new file instead. The file holds no commas or quotes inside a field: the reader splits on commas only and refuses a quote.

## Files

- `src/RSipe.DAL/Entities/`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Seed/`, `src/RSipe.DAL/Migrations/20261208041948_AddRecipes.cs`, `src/RSipe.DAL/Migrations/20261214084507_AddRecipeLanguage.cs`
- `src/RSipe.Lib/Recipes/RecipeLanguages.cs` (the codes, the page's tag, the guess from a text), `RecipeSave.cs`, `RecipeDetails.cs`, `RecipeRules.cs`
- `tests/RSipe.App.Tests/RecipeLanguageApiTests.cs`, `tests/RSipe.Lib.Tests/Recipes/RecipeLanguagesTests.cs`
- `src/RSipe.App/Recipes/`, `src/RSipe.App/Security/DevelopmentSignIn.cs`, `src/RSipe.App/Security/DevelopmentSignInHandler.cs`, `src/RSipe.App/Security/Members.cs`, `src/RSipe.App/Security/RequireMemberFilter.cs`, `src/RSipe.App/Program.cs`
- `tests/RSipe.App.Tests/RecipeApiTests.cs`, `tests/RSipe.App.Tests/IngredientSeedTests.cs`, `tests/RSipe.App.Tests/LandingPageTests.cs`, `tests/RSipe.App.Tests/Support/AppFactory.cs`, `tests/RSipe.App.Tests/Support/FactoryClients.cs`
