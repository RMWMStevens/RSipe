# Recipe API

The calls that read and write recipes and ingredients, and the rules a save follows. Who sees and changes what, the tables, the Development sign-in and the seed list are in [Recipe data](recipe-data.md).

Every call needs a signed-in member: without one it answers 401. Errors are JSON ProblemDetails.

| Call | Answer |
|---|---|
| `GET /api/v1/recipes` | The list, newest first, with only what the list shows, also when it was listed, its views, when the caller last opened it and when the caller pinned it ([Pins and views](pins-and-views.md)). Without `by` it holds every published recipe and the caller's drafts; `by=home` holds the caller's own recipes, the ones they pinned and the published ones of members who share a [group](groups.md#the-lists) with them (the start screen), and `by=others` the published recipes of members who share no group with them (the [Find page](find.md)). Optional parameters `q`, `by`, `types`, `ready`, `readymin`, `with`, `without` and `fits` search and filter it, see [Search and filters](search.md#api); a bad one gives 400. A summary has `breaksRules`, `fitsWithSwaps` and `dislikes`, see [Food rules](food-rules.md#api) and [Who's eating](whos-eating.md) (`eating` takes its pick), and `version` and `contentStamp`, which the device compares with its [offline copies](offline-recipes.md#the-sync) (the stamp goes up with each photo and contributed variation change, the version with each save) |
| `GET /api/v1/recipes/cooks` | The members the Cook filter of the [Find page](find.md) offers: id and name, without the members of the caller's [groups](groups.md#the-lists) |
| `GET /api/v1/recipes/{id}` | The whole recipe, or 404 for someone else's draft |
| `POST /api/v1/recipes` | Creates a draft for the caller: 201 with the recipe |
| `PUT /api/v1/recipes/{id}` | Saves the whole recipe: 200 with it, its `version` one higher |
| `POST /api/v1/recipes/{id}/publish` | Publishes: 200 with the recipe; again on a published recipe changes nothing |
| `DELETE /api/v1/recipes/{id}` | Deletes: 204 |
| `GET /api/v1/ingredients` | The catalogue for the ingredient picker: id, names, short words, diet and allergens (`null` when not known), as [Who sees and changes what](recipe-data.md#who-sees-and-changes-what) says |
| `POST /api/v1/recipes/{id}/views`, `PUT` and `DELETE /api/v1/recipes/{id}/pin` | Count a view, pin and unpin for the caller, see [Pins and views](pins-and-views.md#api). `GET /api/v1/recipes/{id}` has `isPinned` |
| `/api/v1/recipes/{id}/share` | The recipe's share link, see [Share links](share-links.md#api) |
| `/api/v1/recipes/{id}/variations`, `/api/v1/recipes/variations` | Variations other members add to a recipe, and a member's own list, see [Contributed variations](contributed-variations.md#api) |
| `/api/v1/recipes/{id}/photos/…` | The recipe's photos: `PUT` and `DELETE` on `…/photos/dish` and `…/photos/box`, `GET` on `…/photos/{name}`, see [Photos](photos.md#on-the-server). `GET /api/v1/recipes/{id}` has `dishPhoto` and `boxPhoto` (name and sizes, or `null`), and the list has `photoName` |
| `/api/v1/products/{barcode}`, `POST …/photos/box/product` | A box's page data, its shared cooking time, and the box photo from Open Food Facts, see [Barcode scan](barcode-scan.md#the-server) |
| `GET /api/v1/ingredients/grams-per-cup`, `POST /api/v1/import/link` | For the recipe import: see [Recipe import](import.md) and [grams per cup](import-text.md#grams-per-cup) |

- **Rights:** only the author saves, publishes or deletes (403 for others; 404 when it is someone else's draft). A group filter, `RequireMemberFilter`, answers 401 for every call in the group, so a new endpoint can't forget it. `JsonOnlyFilter` answers 415 to a body that is not JSON (see [Security headers](security-headers.md#calls-from-other-sites)); the photo upload is the one other body, with a content type of its own.
- **Layers:** `RecipeEndpoints` reads the body, calls `RecipeOrchestrator` (or `ContributionOrchestrator` for a contributed variation, see [Contributed variations](contributed-variations.md#api)) and turns its outcome into a status code. `RecipeOrchestrator` holds the rights, the rules, the stale check and the ingredient lookup, and reads and writes through `RSipeDbContext`. It is split by topic: `RecipeOrchestrator.cs` (one recipe, the ingredient lists), `RecipeOrchestrator.List.cs` (the list, its filters and the cooks), `RecipeOrchestrator.Lines.cs` (resolving the ingredient lines) and `RecipeOrchestrator.Save.cs` (create, save, publish and delete). `RecipeVisibility` says which recipes a member sees, and `RecipeMapping` turns a stored recipe into the API's records. The body of a create or a save is limited to 1 MiB, by the app (`Program.cs`) and by Apache. The rules for the text of a recipe do not add up to that limit: a recipe with 10 variations that each hold 50 steps of 2000 characters is over it, and a save of it is refused with 413 before the rules run. Real recipes are a few KB, so the limit and the rules are left as they are.
- **A save** sends the whole recipe with the `version` it started from. An older version gets 409; two saves at once run one after the other (each opens a write transaction first), and the second gets 409 from the version check. A line names a catalogue ingredient by id, or a new one by name: the server reuses an ingredient with the same normalized name in either language, else saves the name in the [recipe's language](recipe-data.md#recipe-language).
- **Logging:** a refused or rejected call logs the recipe id, the action and the broken rules, never who called: a warning for 403 and 400, Information for 404 and 409. A call without a member logs its route template at Information, because every start of the app without a signed-in member makes one.
- **Rules** (`RecipeRules`, the same in the editor): name 1 to 120 characters on one line (a required name, source name, brand or new ingredient name that is empty after normalizing, such as one of only zero-width spaces, soft hyphens or loose accent marks, counts as empty); description at most 2000; at most 100 lines and 50 steps; step text 1 to 2000; amount above 0 and at most 100000; step duration 0 to 1440 minutes; ready-in 0 to 10080; yield 1 to 1000; a website source needs a name and a link, a product source a brand, and may have a `sourceBarcode` (a code `Barcode.TryNormalize` accepts, else `UnknownValue`; it is stored in the 8 or 13 digit form and dropped for any other source; a save without the field keeps the stored barcode, for a client from before the scan, and an empty one removes it); a link is at most 500 characters and starts with `https://` or `http://`; section at most 60, note 200, a new ingredient's name 80, source name and brand 120. A 400 lists the broken rules per field, such as `{"errors": {"sourceLink": ["LinkNotWeb"]}}`; the client shows its own text for each.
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

## Files

- `src/RSipe.Lib/Recipes/RecipeSave.cs`, `RecipeDetails.cs`, `RecipeRules.cs`, `RecipeRules.Variations.cs` (the rules for variations)
- `src/RSipe.App/Recipes/` (`RecipeOrchestrator.cs`, `RecipeOrchestrator.List.cs`, `.Lines.cs`, `.Save.cs`, `RecipeVisibility.cs`, `RecipeMapping.cs`), `src/RSipe.App/Security/RequireMemberFilter.cs`, `src/RSipe.App/Program.cs`
- `tests/RSipe.App.Tests/RecipeApiTests.cs` (the sign-in, the list and the rights), `RecipeCreateApiTests.cs`, `RecipeIngredientsApiTests.cs`, `RecipeSaveApiTests.cs`, `RecipePublishApiTests.cs`, `Support/RecipeApiKit.cs`, `tests/RSipe.App.Tests/RecipeLanguageApiTests.cs`
