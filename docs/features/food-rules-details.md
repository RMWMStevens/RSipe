# Food rules: device, API, privacy and data

What stands behind [food rules](food-rules.md): what the device keeps, the calls, what is logged and the tables.

## On the device

The rules live in memory only (`FoodRulesStore`), never in `localStorage`: they can hold health data. The store holds `Checked`: the member's own rules and the group part (`Checked.Merged` is what the checks use). It loads them once per sign-in, on the first page that needs them (the start screen, Find under "Suggested", a recipe, cooking mode, the shopping list, the filters sheet or the rules page; the shopping list holds its lines until they are in or failed, see [Shopping list amounts](shopping-list-amounts.md#variations-and-swaps)), and again after a change to a group (`Invalidate`) or a [Who's eating](whos-eating.md) pick (`Forget`). A failed load, while no rules are loaded in this sign-in, sets `LoadFailed` (see [When the rules can't be loaded](food-rules.md#what-the-member-sees)). A page does not wait for them to start: it draws the marks when they arrive. `AccountStore.SignedOutAsync` forgets them, and an answer that was still on its way when the member signed out is dropped. The device copy of the recipe list does not hold `BreaksRules`, `FitsWithSwaps`, `FitsWithVariation` or `OnlyTooSpicy`, so the card mark comes with the fresh list.

## API

All calls need a signed-in member (401 without) and always act on the caller: no route takes a user id.

| Call | Answer |
|---|---|
| `GET /api/v1/me/checked-food-rules` | `{mine, group}`: `mine` is the rules as below, `group` is `null` or the part of the others eating: the merge and, per person, the rules and dislikes with names, as [Food rules of a group](group-food-rules.md) says. `?eating=` takes the [Who's eating](whos-eating.md#how-the-pick-reaches-the-checks) pick. The client reads this one |
| `GET /api/v1/me/food-rules` | `{diet, avoidAllergens, avoidIngredients, dislikeIngredients, shareWithGroups, rememberWhatIAte, spiceMax}`: the diet is `null`, `Vegetarian` or `Vegan`; `spiceMax` is the [spice limit](highest-spice-level.md#data); the allergens are flags such as `"Gluten, Milk"`; the ingredients are `IngredientName`s |
| `PUT /api/v1/me/food-rules` | Replaces everything in one transaction: `{diet, avoidAllergens, avoidIngredients: [ids], dislikeIngredients: [ids], shareWithGroups, rememberWhatIAte, spiceMax}` (the last three are optional). 200 with the saved rules |

A save answers 400 with ProblemDetails for: a body sent as JSON that does not read as food rules (such as text that is not JSON), or a body without a content type; a diet other than none, Vegetarian or Vegan; an allergen flag that is not one of the 14; a spice limit other than none, Not spicy, Mild or Medium; a missing or `null` ingredient list; more than 50 ingredient rules; a repeated ingredient; an ingredient in both lists; an id that is not in the catalogue the member can see (an id the member already has in their rules is allowed, so a rule on an ingredient that became hidden can still be saved). Nothing is saved on a 400. The server logs only the name of the broken rule (`Food rules: save rejected, InBothLists`). `JsonOnlyFilter` answers 415 to a body with another content type, such as a form (see [Security headers](security-headers.md#calls-from-other-sites)).

`GET /api/v1/recipes` marks each summary with `breaksRules`, `fitsWithSwaps`, `fitsWithVariation` and `onlyTooSpicy` (left out of the JSON when false), see [The list's marks](#the-lists-marks). `fits=1` leaves out the recipes with `breaksRules` and neither of the other two, see [Search and filters](search-api.md#api). With other people eating the marks use the merged rules (`RuleLookup`). `breaksRules` looks at the lines of the recipe as written (not at the lines a variation adds), and is `true` when a line has an avoided ingredient, an avoided allergen the ingredient is known to have, or a diet the member's diet does not allow. It is also `true` for a recipe above the [spice limit](highest-spice-level.md#the-list), and `onlyTooSpicy` then says whether the spice is all that is left. An ingredient with no labels breaks nothing, so the filter keeps its recipe (unless it is too spicy). `IngredientName` carries `allergens` (`null` when not known) in the recipe details, in the variation changes and in `GET /api/v1/ingredients`.

## The list's marks

The [diet and allergen filters](diet-and-allergen-filters.md) judge recipes against their own rules and add their own field, `filterFit`.

The list query works out `breaksRules` and `fitsWithSwaps` for the recipe as written, in SQL. Then `RecipeOrchestrator.WithVariationMarksAsync` looks at the variation that a breaking recipe opens in (`FitVariation.Check`). The pick is the recipe page's own: the author's variations in their order, then the reader's own contributed ones, then the others, each group best rated first. One marked "Needs an update" never counts, and only the picked variation is judged.

| The page opens | `fitsWithVariation` | `fitsWithSwaps` |
|---|---|---|
| A variation where every line still avoided has a fitting swap | true | false |
| A variation that keeps a line no swap fits | false | false |
| No variation | false | true when every breaking line has a fitting swap |

- The check runs only for rules that a variation code answers (`FitVariation.CodesFor`): a vegan or vegetarian diet, or an avoided gluten or milk.
- It reads the breaking recipes' variations with such a code, the author's and the members', then the lines of the recipes that have one. It reads ratings only where a recipe has two or more such members' variations.
- With `fits=1` the list query also keeps a recipe that has a variation with such a code. `RecipeSorter.Fitting` then drops the ones that still break.
- A recipe above the [spice limit](highest-spice-level.md#the-list) is marked as breaking after these marks, whatever a variation or swap solves.
- The [offers](offers.md) page uses `breaksRules` only, so it judges recipes as written. So do the dislike count, Must have and Leave out.

## Privacy

- **Logs, spans, metrics:** none holds a rule, an allergen, the diet, the spice limit or the value of `fits`. The SQL text of a span (parameter values are not exported) does show the shape of a query, and that shape follows the rules: whether the caller has a diet, avoids an allergen or avoids ingredients (and how many), whether someone eating has a spice limit (in a list call with `fits=1`; the level is a parameter), whether a list call used `fits` or read variations (and for how many codes), which of the member's settings a save changed (only changed columns are written), and how many rows it writes. Only the operator reads spans. Making the text the same for every member was left out: a save writes one row per rule, so a count would show anyway. The span of a list call shows its query string as `Redacted` ([Logging](logging.md#what-is-never-sent)). `FoodRulesPrivacyTests` checks the logs, spans and metrics of a save, a read, a list with `fits=1` and a rejected save, and the logs of the group calls. Apache's own access log for rsipe.com does hold the query string of a list call, so `fits=1` ([Search](search-api.md#api), [record 8 of Logging and monitoring](../decisions/20261207-logging-and-monitoring.md#8-may-apaches-access-log-for-rsipecom-keep-the-query-string)).
- **Groups:** a member's rules and dislikes count, with the member's name, in the checks of a person in a group both accepted, while the member shares. A person who is only invited, or who switched sharing off, is in no field of any call, only a name under "Not checked". The group part is never stored or logged.
- **Leaving:** `AccountOrchestrator.RemoveAsync` deletes the member's rules and clears the diet and the spice limit, for leaving and for removal by the admin, see [Accounts](accounts.md#leaving). The "Delete your account?" page says so ("Your food rules and diet are deleted.").
- **Backups:** the nightly copies of the database hold the rules for up to 30 days ([Backups](backups.md)).

## Data

`Users.Diet` is a nullable `INTEGER`: the catalogue's `DietLevel` (Vegan 1 or Vegetarian 2; empty for none). An ingredient breaks the diet when its level is higher than the member's, so one compare does it. `Users.SpiceMax` holds the [spice limit](highest-spice-level.md#data). The table `FoodRules` has one row per rule: `UserId`, `Kind` (`AvoidIngredient`, `DislikeIngredient` or `AvoidAllergen`), and an `IngredientId` or an `Allergen` flag. Each avoided allergen is one row, so the list query can match one flag mask. A check constraint keeps `Kind` to the three values, and two unique filtered indexes keep one row per user and allergen, and one per user and ingredient. The foreign key to `Users` cascades, but leaving keeps the `User` row, so `RemoveAsync` deletes the rules by hand. The foreign key to `Ingredients` restricts. The migration `AddFoodRules` only adds, so the release before it runs on the new schema.

## Files

- `src/RSipe.DAL/Entities/FoodRule.cs`, `src/RSipe.DAL/Entities/User.cs`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Migrations/20261210222952_AddFoodRules.cs`
- `src/RSipe.App/Food/`, `src/RSipe.App/Recipes/RecipeOrchestrator.cs` and its partial files (`RecipeOrchestrator.List.cs`, `.Fit.cs`, `.Lines.cs`, `.Save.cs`), `ContributionMapper.cs` (the best-rated order), `RecipeRatingOrchestrator.cs`, `src/RSipe.Lib/Food/FitVariation.cs`, `FitCandidate.cs`, `src/RSipe.App/Recipes/RecipeEndpoints.cs` (`fits`), `src/RSipe.App/Login/AccountOrchestrator.cs`, `src/RSipe.App/Program.cs`, `src/RSipe.Lib/RSipeJsonContext.cs`
- `src/RSipe.Client/Services/FoodRulesStore.cs`, `AccountApi.cs`, `AccountStore.cs`, `RecipeSearchState.cs`
- `tests/RSipe.Lib.Tests/Food/`, `tests/RSipe.App.Tests/FoodRulesApiTests.cs`, `FoodRulesListTests.cs`, `FoodRulesLeaveTests.cs`, `FoodRulesMigrationTests.cs`, `FoodRulesPrivacyTests.cs`, `FoodRulesStoreTests.cs`, `FoodStringsTests.cs`, `FoodFitsMarkupTests.cs`, `VariationFitListTests.cs`, `SessionEndTests.cs`, `Support/FoodKit.cs`, `tests/RSipe.Lib.Tests/Recipes/RecipeQueryTests.cs`
