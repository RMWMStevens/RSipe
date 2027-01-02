# Recipe API

The calls that read and write recipes and ingredients, and the rules a save follows. Who sees and changes what, the tables, the Development sign-in and the seed list are in [Recipe data](recipe-data.md).

Every call needs a signed-in member: without one it answers 401. Errors are JSON ProblemDetails.

| Call | Answer |
|---|---|
| `GET /api/v1/recipes` | The list, newest first, with only what the list shows, also when it was listed, its views, when the caller last opened it and when the caller pinned it ([Pins and views](pins-and-views.md)). Without `by` it holds every published recipe and the caller's drafts; `by=home` holds the caller's own recipes, the ones they pinned or added and the published ones of members who share a [group](groups.md#the-lists) with them (the start screen), and `by=others` the published recipes of members who share no group with them (the [Find page](find.md)). Optional parameters `q`, `by`, `types`, `ready`, `readymin`, `with`, `without`, `fits`, `status`, `seasons`, `spice`, `style`, `rating` and `source` search and filter it, see [Search and filters](search-api.md#api); a bad one gives 400. A summary has `breaksRules`, `fitsWithSwaps`, `fitsWithVariation`, `onlyTooSpicy` and `dislikes`, see [Food rules](food-rules-details.md#api), [Highest spice level](highest-spice-level.md#the-list) and [Who's eating](whos-eating.md) (`eating` takes its pick), `lastDayEaten` (the last day someone eating had the recipe, see [Cooked meals](cooked-meals.md#data-and-calls)), and `version` and `contentStamp`, which the device compares with its [offline copies](offline-recipes.md#the-sync) (the stamp goes up with each photo and contributed variation change, the version with each save). `notesStamp` does the same for [personal notes](personal-notes.md#how-the-device-keeps-up), and is left out at 0 |
| `GET /api/v1/recipes/cooks` | The members the Cook filter of the [Find page](find.md) offers: id and name, without the members of the caller's [groups](groups.md#the-lists) |
| `GET /api/v1/recipes/{id}` | The whole recipe, or 404 for someone else's draft. Each line's ingredient carries `nutrition` (its NEVO values per 100 g, grams per piece and grams per cup; `null` without a linked food), see [Nutrition](nutrition.md#how-the-values-travel) |
| `POST /api/v1/recipes` | Creates a draft for the caller: 201 with the recipe; 200 with the recipe made before when the caller sent this `createKey` already ([sent again](#a-create-or-save-that-is-sent-again)); 429 over the [daily limit](recipes.md#daily-limits) |
| `PUT /api/v1/recipes/{id}` | Saves the whole recipe: 200 with it, its `version` one higher |
| `POST /api/v1/recipes/{id}/publish` | Publishes: 200 with the recipe; again on a published recipe changes nothing |
| `DELETE /api/v1/recipes/{id}` | Deletes: 204 |
| `GET /api/v1/ingredients` | The catalogue for the ingredient picker: id, names, short words, pack size, diet and allergens (`null` when not known; no nutrition values), as [Who sees and changes what](recipe-data.md#who-sees-and-changes-what) says |
| `POST /api/v1/recipes/{id}/views`, `PUT` and `DELETE /api/v1/recipes/{id}/pin`, `PUT` and `DELETE /api/v1/recipes/{id}/add` | Count a view, pin and unpin, add to and remove from the caller's own recipes, see [Pins and views](pins-and-views.md#api). `GET /api/v1/recipes/{id}` has `isPinned` and `isAdded` |
| `DELETE /api/v1/recipes/{id}/replaced` | Closes the caller's notes about ingredients the admin replaced in the recipe (`replacedIngredients` in the answer of `GET`), see [Admin ingredients](admin-ingredients.md#the-note-for-the-author) |
| `PUT` and `DELETE /api/v1/recipes/{id}/note` | The caller's note on the recipe, see [Personal notes](personal-notes.md#data-and-calls). `GET /api/v1/recipes/{id}` has `notes` |
| `PUT` and `DELETE /api/v1/recipes/{id}/rating` | The caller's rating on the recipe, see [Ratings](ratings.md#data-and-calls). `GET /api/v1/recipes/{id}` has `ratings`, and the list has `ratingAverage` and `ratingCount` |
| `GET`, `PUT` and `DELETE /api/v1/recipes/{id}/cooked` | The people the caller can mark as having eaten the recipe, a save of the mark, and an undo of it, see [Cooked meals](cooked-meals.md#data-and-calls). The list has `lastDayEaten` |
| `/api/v1/recipes/{id}/history` | The author's older versions of the recipe, one version, and `POST …/restore`, see [Recipe history](recipe-history.md#calls) |
| `/api/v1/recipes/{id}/share` | The recipe's share link, see [Share links](share-links.md#api) |
| `GET` and `PUT /api/v1/recipes/{id}/translation/{language}` | The translated texts a member can correct, and a save of the changed ones, see [Translation corrections](translation-corrections.md#the-api) |
| `/api/v1/recipes/{id}/variations`, `/api/v1/recipes/variations` | Variations other members add to a recipe, and a member's own list, see [Contributed variations](contributed-variations.md#api) |
| `/api/v1/recipes/{id}/photos/…` | The recipe's photos: `PUT` and `DELETE` on `…/photos/dish` and `…/photos/box`, `GET` on `…/photos/{name}`, see [Photos](photos-server.md#on-the-server). `GET /api/v1/recipes/{id}` has `dishPhoto` and `boxPhoto` (name and sizes, or `null`), and the list has `photoName` |
| `/api/v1/products/{barcode}`, `POST …/photos/box/product` | A box's page data, its shared cooking time, and the box photo from Open Food Facts, see [Barcode scan](barcode-scan.md#the-server) |
| `GET /api/v1/ingredients/grams-per-cup`, `POST /api/v1/import/link` | For the recipe import: see [Recipe import](import.md) and [grams per cup](import-text.md#grams-per-cup) |

- **Rights:** only the author publishes; the author, and on a published recipe the admin, save and delete (403 for others; 404 when it is someone else's draft). A group filter, `RequireMemberFilter`, answers 401 for every call in the group, so a new endpoint can't forget it. `JsonOnlyFilter` answers 415 to a body that is not JSON (see [Security headers](security-headers.md#calls-from-other-sites)); the photo upload has a content type of its own.
- **Layers:** `RecipeEndpoints` reads the body, calls `RecipeOrchestrator` (or `ContributionOrchestrator` for a contributed variation, see [Contributed variations](contributed-variations.md#api), `RecipeActivityOrchestrator` for views, pins, adds and closed notes, `PersonalNoteOrchestrator` for [personal notes](personal-notes.md), `RecipeRatingOrchestrator` for [ratings](ratings.md) or `CookedOrchestrator` for [cooked meals](cooked-meals.md#data-and-calls)) and turns its outcome into a status code. `RecipeOrchestrator` holds the rights, the rules, the stale check and the ingredient lookup, and reads and writes through `RSipeDbContext`. It is split by topic: `RecipeOrchestrator.cs` (one recipe, the ingredient lists), `RecipeOrchestrator.List.cs` (the list, its filters and the cooks), `RecipeOrchestrator.Fit.cs` (the list's marks for variations), `RecipeOrchestrator.Lines.cs` (resolving the ingredient lines), `RecipeOrchestrator.Save.cs` (create, save, publish and delete) and `RecipeOrchestrator.History.cs` ([older versions](recipe-history.md)). `RecipeVisibility` says which recipes a member sees, and `RecipeMapping` turns a stored recipe into the API's records. A request body is limited to 1 MiB (1,048,576 bytes), by the app (`Program.cs`) and by Apache. [The size budget](#the-size-budget) keeps a recipe under it.
- **A save** sends the whole recipe with the `version` it started from. An older version gets 409; two saves at once run one after the other (each opens a write transaction first), and the second gets 409 from the version check. A line names a catalogue ingredient by id, or a new one by name: the server reuses an ingredient with the same normalized name in either language, or the one it is the plural or the only short word of, else saves the name in the [recipe's language](recipe-data.md#recipe-language).
- **Logging:** a refused or rejected call logs the recipe id, the action and the broken rules, never who called: a warning for 403 and 400, Information for 404 and 409. A call without a member logs its route template at Information, because every start of the app without a signed-in member makes one.
- **Rules** (`RecipeRules`, the same in the editor): name 1 to 120 characters on one line (a required name, source name, brand or new ingredient name that is empty after normalizing, such as one of only zero-width spaces, soft hyphens or loose accent marks, counts as empty); description at most 2000; at most 100 lines and 50 steps; step text 1 to 2000; amount above 0 and at most 100000; step duration 0 to 1440 minutes; ready-in 0 to 10080; yield 1 to 1000; a website source needs a name and a link, a product source a brand, and may have a `sourceBarcode` (a code `Barcode.TryNormalize` accepts, else `UnknownValue`; it is stored in the 8 or 13 digit form and dropped for any other source; a save without the field keeps the stored barcode, for a client from before the scan, and an empty one removes it); a link is at most 500 characters and starts with `https://` or `http://`; section at most 60, note 200, a new ingredient's name 80, source name and brand 120; no gap (`...`, three or more dots in a row, or `…`) in a new ingredient's name, on every save, and none in the name, description, sections, notes, steps or variations of a recipe to publish (a draft may keep one); no [link, email address or phone number](#links-contact-details-and-invisible-characters) in a text; the whole save at most 1,000,000 bytes ([the size budget](#the-size-budget)). A 400 lists the broken rules per field, such as `{"errors": {"sourceLink": ["LinkNotWeb"]}}`; the client shows its own text for each.
- **Publishing** also needs at least one type, one ingredient and one step, and every ingredient named in a step (`steps.ingredients`, `NeedsIngredientsInSteps`: see [Ingredient coverage](ingredient-coverage.md)). A published recipe keeps to that on every save.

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

## A create or save that is sent again

The answer to a call can get lost, and the device then sends it again (see [Offline drafts](offline-drafts.md)).

- **`basedOn`**, the id of the recipe a [copy](copy-a-recipe.md) was made from, is read by a create only. A recipe's answer carries `basedOn` as `{recipeId, name, authorName, language}`.
- **A create** may carry `createKey`, a UUID the device makes for a new recipe. The column `Recipes.CreateKey` is unique per author. A create with a key that author used already makes nothing: it answers 200 with the recipe that key made, as it is now, before any rule is checked. A create without a key makes a recipe every time.
- **A save** from an older version whose content is already what the server holds answers 200 with the stored recipe and changes nothing: the version stays. The server resolves the body as a save does and compares the result with the stored recipe, so a trimmed space or an amount of 2 for 2.0 is no difference. Any real difference answers 409.

## The size budget

The field limits do not add up to the 1 MiB body limit: a recipe with 10 variations that each hold 50 steps of 2000 characters is far over it. So one rule covers the whole save. `RecipeRules.BodyBytes` counts the bytes of the JSON that sends a `RecipeSave` or a `ContributedVariationSave`, and `CheckSave`, `CheckPublish` and `CheckContributed` add `TooBig` on the field `recipe` when the count is over `RecipeRules.BodyMax` (1,000,000 bytes). The 48,576 bytes below 1 MiB are a margin for fields added later.

- **Counted as sent:** `BodyBytes` writes the save with `RSipeJsonContext`, the context the client sends with, into a stream that only counts, so it holds no copy of the body. The default escaping makes a letter such as `é`, a quote, `<` or `+` take 6 bytes, and an emoji 12; plain ASCII takes 1. Spaces at the start or end count, because they travel too (the field limits count trimmed text).
- **The editor** runs it on Save, Next and Publish with the other rules, and so does the page for a [contributed variation](contributed-variations.md#rules). Over the budget it sends nothing, keeps what was typed, and shows "This recipe is too long. Shorten a text or remove a variation." at the top of the page it is on (`RuleTooBig`, [the editor](recipe-editor.md#the-editor)).
- **The server** runs the same function on the body of a create, a save and a contributed variation, so a recipe the editor lets through is not refused for its size, and a client that skips the check gets `400` with `{"errors":{"recipe":["TooBig"]}}` and nothing is stored. A publish has no body: it skips the rule, because the stored recipe passed it when it was saved (or is older than the rule) and counts a few bytes more when read back (a version with another digit).
- **A body over 1 MiB anyway** (a client that skips both checks) answers `413` problem details. Kestrel throws `BadHttpRequestException` when the endpoint reads the body; `BodyTooLargeMiddleware`, inside the API's error handling, turns it into the status and logs a warning, not an error. Apache answers its own plain-text 413 first when a request through it announces the size. The client shows the same message for any 413 (`ApiOutcome.TooLarge`), not "Couldn't save".
- **Who can reach it:** only a recipe with several long variations. A recipe without variations stays under the budget at every field limit, all non-ASCII too (the import test below builds one). A contributed variation cannot reach it today (at most 50 steps of 2000 characters at 6 bytes is 600,000 bytes, plus its changes), but the rule stays on it so a later change of the limits is safe.
- **Existing recipes** are untouched. A stored recipe between 1,000,000 bytes and 1 MiB opens as usual and gets the message on its next save.
- **Import** keeps within it: a draft at every import limit (100 lines, 50 steps of 2000 characters, all non-ASCII) is under the budget, so an import never builds a recipe that cannot be saved (`RecipeSizeTests`).

```mermaid
flowchart LR
    Save["Save, Next or Publish"] --> Count["BodyBytes: JSON as sent"]
    Count -->|"1,000,000 or less"| Send["Send"]
    Count -->|over| Message["Message at the top, nothing sent"]
    Send --> Server["Server: the same BodyBytes"]
    Server -->|over| Bad["400 recipe: TooBig"]
    Send -->|"over 1 MiB"| Big["413: Apache or the app"]
    Big --> Message
    Bad --> Message
```

## Links, contact details and invisible characters

Text that others read holds no link, email address or phone number, so an ad or a phishing text has nowhere to send a reader. It applies to every text a member types: the recipe's name, description, step texts, line notes, section names, new ingredient names, source name and brand, a variation's name and steps (the author's and a contributed one), a [group's name](groups.md#rules), the tips of a [swap](swaps.md) and the name of a [box a scan did not know](barcode-scan.md). The source link is the one field for a link. Display names are typed by the admin in the invite and have their own rule.

```mermaid
flowchart LR
    Typed["Typed text"] --> Clean["InvisibleText.Remove"]
    Clean --> Find["ContactDetails.Find"]
    Find -->|nothing| Saved["Saved"]
    Find -->|link, email or phone| Refused["400: field and rule"]
```

The editor, the group pages and the product page run both before they send. The swaps page runs both to check, and sends the tips as typed. The server runs both on every save, drafts too. A stored text is not rewritten: it is checked at its next save or publish.

- **Invisible characters** are taken out without a message: control characters (a tab becomes a space, a line break stays), format characters such as zero-width, bidi and tag characters, and the line and paragraph separators. The joiner inside an emoji (U+200D) stays. A field left empty counts as empty.
- **A link** starts with `http://`, `https://` or `www.`, or is a name with a web ending from a fixed list (`ContactDetails.WebEndings`, such as `.com`, `.nl`, `.ly`). Some endings that are also common words (`to`, `it`, `in`) are not on it, and `de` counts only with a path. An ending with one capital first also needs a path: `sauce.Be quick` is a missing space, `Bit.Ly/abc` is a link. A source name or brand may be a bare domain (no path), because the link import fills the source name with the host.
- **An email address** is a name, `@` and a domain with a dot.
- **A phone number** is 9 or more digits with at most one space, dash, dot or bracket between two of them (a dash with a space on each side counts as one, as does a closing bracket with its space), and an optional `+` first. So `06 - 12345678` and `(020) 123 45 67` count; `10-12 min`, `200/180`, years and a date with a time (`24-12-2025 18.00`) pass.
- **The answer** names the field and one of `LinkInText`, `EmailInText` and `PhoneInText`, such as `{"errors":{"steps[2].text":["LinkInText"]}}`, and never the text. The client checks its own text first, so its message also names the bit to take out. The log holds the field and the rule.

The check reads character by character, with no regular expression engine, because it is in the client's download.

## Files

- `src/RSipe.Lib/Text/InvisibleText.cs`, `ContactDetails.cs`, `Gaps.cs`, `src/RSipe.Lib/Recipes/RecipeCleaning.cs`, `RuleError.cs`, `RecipeRule.cs`, `src/RSipe.Client/Services/DraftCleaning.cs`, `ApiCall.cs`, `tests/RSipe.Lib.Tests/Text/ContactDetailsTests.cs`, `InvisibleTextTests.cs`, `GapsTests.cs`, `tests/RSipe.Lib.Tests/Recipes/ContactRulesTests.cs`, `tests/RSipe.App.Tests/ContactTextApiTests.cs`, `ContactTextClientTests.cs`, `RecipeGapApiTests.cs`
- `src/RSipe.Lib/Recipes/RecipeSave.cs`, `RecipeDetails.cs`, `RecipeRules.cs`, `RecipeRules.Variations.cs` (the rules for variations), `RecipeRules.Size.cs` (the size budget)
- The 413: `src/RSipe.App/Hosting/BodyTooLargeMiddleware.cs`, `ErrorHandlingExtensions.cs`, `src/RSipe.Client/Services/ApiCall.cs`, `ApiOutcome.cs`; the tests: `tests/RSipe.Lib.Tests/Recipes/RecipeSizeTests.cs`, `SizedRecipes.cs`, `tests/RSipe.App.Tests/RecipeSizeApiTests.cs`, `BodyTooLargeMiddlewareTests.cs`, `RecipeSizeClientTests.cs`
- `src/RSipe.App/Recipes/` (`RecipeOrchestrator.cs`, `RecipeOrchestrator.List.cs`, `.Fit.cs`, `.Lines.cs`, `.Save.cs`, `RecipeVisibility.cs`, `RecipeMapping.cs`), `src/RSipe.App/Security/RequireMemberFilter.cs`, `src/RSipe.App/Program.cs`
- `tests/RSipe.App.Tests/RecipeApiTests.cs` (the sign-in, the list and the rights), `RecipeCreateApiTests.cs`, `RecipeIngredientsApiTests.cs`, `RecipeSaveApiTests.cs`, `RecipeResendApiTests.cs`, `RecipePublishApiTests.cs`, `Support/RecipeApiKit.cs`, `tests/RSipe.App.Tests/RecipeLanguageApiTests.cs`
