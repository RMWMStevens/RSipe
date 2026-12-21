# Food rules

A member says what they avoid or don't like: a diet, allergens and single ingredients. RSipe then warns on a recipe, in cooking mode and on the recipe list, and can pick a fitting variation. Only the member can change their rules. They are private until the member accepts a group: then the others in it see them with the member's name, in their warnings and on the group page, unless the member switches sharing off (the checkbox below). The warnings are an aid, not a guarantee: they are only as good as the labels of the catalogue ingredients.

## What the member sees

```mermaid
block-beta
    columns 3
    back["‹ Back"] title["Food rules"]:2
    diet["Diet: (•) None  ( ) Vegetarian  ( ) Vegan"]:3
    allergens["Avoid, allergens: [ ] Gluten [x] Milk [ ] Eggs … (14 checkboxes)"]:3
    avoid["Ingredients you avoid: Add an ingredient + chips"]:3
    dislike["Don't like: Add an ingredient + chips"]:3
    share["[x] Share my food rules with my groups"]:3
    note["The warnings are an aid, not a guarantee. Only you can change your food rules. Nobody sees them before you accept a group. In a group you accepted, the others see your rules with your name, as long as the switch above is on.   [ Save ]"]:3
```

- **The page** is `/app/account/food-rules`, behind a card on the account page for every member. It loads the rules and the catalogue (`GET /api/v1/ingredients`) when it opens, and saves everything in one call. After a save the "Save" button shows a check mark and "Saved" for 2 seconds, and a hidden status region says "Your food rules are saved." until the next change ([Save button](save-button.md)); a failed save shows a line and the button stays "Save". The [group page](groups.md#the-pages) uses the same controls (`FoodRuleFields`).
- **Who's eating:** the checks below use the member's rules and the rules of the others eating together: the [Who's eating](whos-eating.md) pick, or without one the default group. A warning from a rule that is not the member's names the person ("milk: Anna", "Ben's diet") or the group ("rule of group {name}"), and their dislikes are named too. How it is built is in [Food rules of a group](group-food-rules.md).
- **Sharing with groups:** a checkbox under the pickers, "Share my food rules with my groups", on by default (`Users.ShareFoodRules`). It is saved with the rules (`shareWithGroups` in `PUT /api/v1/me/food-rules`; left out or `null` keeps the stored value, so an older client cannot switch it). It covers dislikes too. Off: the member's rules and dislikes are in nobody else's checks, and the others see "Not checked: {name} does not share their food rules". The member's own checks do not change. It is a setting of the account, so it holds on every device.
- **Diet:** None, Vegetarian or Vegan. Vegetarian avoids fish and meat; Vegan avoids everything that is not vegan.
- **Avoid:** any of the 14 EU allergens, and catalogue ingredients. **Don't like:** catalogue ingredients only. An ingredient is in at most one list, and the two lists hold at most 50 ingredients together; a full list says so and offers no more.
- **The recipe page** shows, above the ingredients, a collapsible block for the picked variation. It starts open while a line is avoided. Its lines are "Leave out: cumin (your rule), butter (milk)", "Check: pesto. Their labels are not known yet." and, quietly, "You don't like: mushrooms". Each line of the list has a word before it: "avoid" (and the line is struck through), "check" or "don't like" (no strike-through). In a step, the name of an avoided ingredient is struck through, with a hidden "(avoid)" for a screen reader. A member with no rules sees no block and no strike-through, unless a person eating with them ([Who's eating](whos-eating.md)) has not accepted or does not share: then the block holds a "Not checked" line for each.
- **A fitting variation** opens on its own when the page opens without `?variation=` in the address, the original has an avoided line, and one of the author's variations fits. A line under the picker says "Shown as Vegan for your food rules" (the name in a span with its own language when that is not the app's, `NameInSentence`). Picking Original, or removing a variation the member contributed (the page then shows Original), keeps Original for that recipe, also when the page opens again (coming back from cooking mode or a timer), until the member picks a variation, picks "Show swaps", opens or saves the food rules page, or the session ends: `FoodRulesStore` holds the pick in memory. Cooking mode's "Show original" only drops the [swaps](swaps.md) (a second set in the store, `SwapsTurnedOff`) and keeps the variation. Cooking mode and the timers follow the variation shown, as for any pick.
- **Cooking mode** shows the same block and marks on the ingredients screen, and above the text of a step that names an avoided ingredient: "Leave out cumin". Ticking a struck line works as for any line.
- **The recipe list** marks a card with a warning icon and "Breaks your food rules", or "Fits with swaps" when every breaking line has a fitting [swap](swaps.md#the-recipe-list). The filters popover has a switch "Fits my food rules" for a member with a diet or an avoid rule, or with such rules among the others eating. On, the list leaves out the marked recipes, except those that fit with swaps. It is a chip, counts as one filter, is `fits=1` in the API, and is off at each start like the other filters.
- **When the rules can't be loaded:** every check acts as if the member has no rules, so the recipe page and cooking mode's ingredients screen show a box where the block sits: "Your food rules could not be loaded, so this page does not warn about them." (Dutch: "Je voedselregels konden niet worden geladen, dus deze pagina waarschuwt er niet voor."), with a "Try again" button. The shopping page shows the same box with "…so the list shows the ingredients without swaps." (`FoodRulesNotice` with `ForShopping`). It is the warning look of the editor's notices (`.notice notice-warning`, `role="alert"`, text 9.0:1 on its background in both themes) and is left out of print. Try again loads the rules again; the box goes and the marks show when it works. It also loads again by itself when the app finds the API reachable again (`FoodRulesNotice`). The box shows only when no rules were loaded in this sign-in: after a change to a group the old rules stay in use, so a failed reload shows nothing. The filters popover's "Fits my food rules" switch stays hidden while the rules are missing. A 401 shows no box: the session ends instead ([Accounts](accounts.md#the-app)). [Roel's decision](../decisions/20261210-food-rules.md#7-where-does-the-notice-for-a-failed-food-rules-load-show-and-how).
- **Not on paper, not on the share page:** the block, the words and the "Shown as" line are left out of print, and the strike-throughs are cancelled, so a printed recipe reads as written. The share page at `/r/{code}` has no member, so it shows none of this.
- **Swaps:** after the fitting variation is picked, each line that is still avoided is swapped for the first fitting [swap](swaps.md) of the catalogue and marked with a star. "Show original" is the pick of "Original". The block lists the swaps. Paper and the share page show the recipe as written.
- **Not the diet and allergen icons:** the row of [diet and allergen icons](diet-and-allergen-icons.md) never reads the rules. A chip for an allergen the member avoids looks like any other, on the recipe page and in cooking mode.
- **Not on the shopping list:** the [shopping list](shopping-list.md) shows no food rule marks. "Add to shopping list" keeps the variation shown, also one the page opened on its own for the rules, and whether the swaps were on; the page sums the lines with the member's swaps on top, and keeps no rule on the device ([Variations and swaps](shopping-list-amounts.md#variations-and-swaps)).

## What each line gets

`FoodRuleCheck.Of` checks one ingredient against the rules and gives one status:

| Status | When | Shown |
|---|---|---|
| Avoid | The ingredient is on the avoid list, or has an avoided allergen, or its diet is one the member's diet does not allow (meat for a vegetarian) | "avoid" word, strike-through, "Leave out" line in the block, with the reasons |
| Check | The member has an allergen rule and the ingredient's allergens are not known, or has a diet and its diet is not known | "check" word, "Check" line in the block |
| Dislike | The ingredient is on the don't-like list | "don't like" word, quiet line in the block |
| (none) | Anything else | Nothing |

Avoid wins over Check, and Check over Dislike: health before taste. An unknown label never counts as a match, so an ingredient with no labels never gives Avoid by its allergen or diet. In the catalogue, `Allergens` is `null` while not known and `None` when the ingredient has none (`LabelsVerified` says whether a person checked it).

```mermaid
flowchart LR
    Rules["FoodRules"] --> Report["FoodRuleReport.Of: one status per shown line"]
    Lines["Applied lines of the picked variation"] --> Report
    Report --> Block["FoodRuleBlock"]
    Report --> Marks["RuleLine: word and strike"]
    Report --> Strikes["StepStrike: avoided names in a step text"]
    Rules --> Fit["FitVariation.Pick"]
    Fit --> Page["Recipe page picks a variation"]
```

- **The fitting variation** (`FitVariation.Pick`): the code of a variation must match the rules (Vegan for a vegan diet; Vegetarian or Vegan for a vegetarian diet; Gluten free for avoided gluten; Dairy free for avoided milk), and its lines must give fewer avoided lines than the original. The first one in the author's order wins. Nothing is picked when the original has no avoided line. Only the author's variations are looked at: a variation that another member [contributed](contributed-variations.md) is never opened on its own, because the author did not make it. A member can still pick one by hand.
- **Names in steps** (`FoodRuleReport.StrikesIn`): the same matching as the amounts in steps (`IngredientMentions`), over every shown ingredient, and only the names of avoided ones are struck. The longest name wins, so "coconut milk" is not struck for an avoided "milk". The match follows the catalogue names and plurals in either language, and the ingredient's [short words](recipe-editor.md#short-words) ("boter" for roomboter).

## On the device

The rules live in memory only (`FoodRulesStore`), never in `localStorage`: they can hold health data. The store holds `Checked`: the member's own rules and the group part (`Checked.Merged` is what the checks use). It loads them once per sign-in, on the first page that needs them (the start screen, a recipe, cooking mode, the shopping list, the filters popover or the rules page; the shopping list holds its lines until they are in or failed, see [Shopping list amounts](shopping-list-amounts.md#variations-and-swaps)), and again after a change to a group (`Invalidate`). A failed load, while no rules are loaded in this sign-in, sets `LoadFailed` (see "When the rules can't be loaded" above). A page does not wait for them to start: it draws the marks when they arrive. `AccountStore.SignedOutAsync` forgets them, and an answer that was still on its way when the member signed out is dropped. The device copy of the recipe list does not hold `BreaksRules`, so the card mark comes with the fresh list.

## API

All calls need a signed-in member (401 without) and always act on the caller: no route takes a user id.

| Call | Answer |
|---|---|
| `GET /api/v1/me/checked-food-rules` | `{mine, group}`: `mine` is the rules as below, `group` is `null` or the part of the others eating: the merge and, per person, the rules and dislikes with names, as [Food rules of a group](group-food-rules.md) says. `?eating=` takes the [Who's eating](whos-eating.md#how-the-pick-reaches-the-checks) pick. The client reads this one |
| `GET /api/v1/me/food-rules` | `{diet, avoidAllergens, avoidIngredients, dislikeIngredients, shareWithGroups}`: the diet is `null`, `Vegetarian` or `Vegan`; the allergens are flags such as `"Gluten, Milk"`; the ingredients are `IngredientName`s |
| `PUT /api/v1/me/food-rules` | Replaces everything in one transaction: `{diet, avoidAllergens, avoidIngredients: [ids], dislikeIngredients: [ids], shareWithGroups}` (the last is optional). 200 with the saved rules |

A save answers 400 with ProblemDetails for: a body sent as JSON that does not read as food rules (such as text that is not JSON), or a body without a content type; a diet other than none, Vegetarian or Vegan; an allergen flag that is not one of the 14; a missing or `null` ingredient list; more than 50 ingredient rules; a repeated ingredient; an ingredient in both lists; an id that is not in the catalogue the member can see (an id the member already has in their rules is allowed, so a rule on an ingredient that became hidden can still be saved). Nothing is saved on a 400. The server logs only the name of the broken rule (`Food rules: save rejected, InBothLists`). `JsonOnlyFilter` answers 415 to a body with another content type, such as a form (see [Security headers](security-headers.md#calls-from-other-sites)).

`GET /api/v1/recipes` marks each summary with `breaksRules` and `fitsWithSwaps` (a marked recipe whose every breaking line has a fitting [swap](swaps.md#the-recipe-list)), and `fits=1` leaves out the marked ones that do not fit with swaps, see [Search and filters](search.md#api). With other people eating the mark uses the merged rules (`RuleLookup`). `breaksRules` looks at the lines of the recipe as written (not at the lines a variation adds), and is `true` when a line has an avoided ingredient, an avoided allergen the ingredient is known to have, or a diet the member's diet does not allow. An ingredient with no labels breaks nothing, so the filter keeps its recipe. `IngredientName` carries `allergens` (`null` when not known) in the recipe details, in the variation changes and in `GET /api/v1/ingredients`.

## Privacy

- **Logs, spans, metrics:** none holds a rule, an allergen, the diet or the value of `fits`. The SQL text of a span (parameter values are not exported) does show the shape of a query, and that shape follows the rules: whether the caller has a diet, avoids an allergen or avoids ingredients (and how many), whether a list call used `fits`, and how many rows a save writes. Only the operator reads spans. Making the text the same for every member was left out: a save writes one row per rule, so a count would show anyway. The span of a list call shows its query string as `Redacted` ([Logging](logging.md#what-is-never-sent)). `FoodRulesPrivacyTests` checks the logs, spans and metrics of a save, a read, a list with `fits=1` and a rejected save, and the logs of the group calls. Apache's own access log for rsipe.com does hold the query string of a list call, so `fits=1` ([Search](search.md#api), [record 8 of Logging and monitoring](../decisions/20261207-logging-and-monitoring.md#8-may-apaches-access-log-for-rsipecom-keep-the-query-string)).
- **Groups:** a member's rules and dislikes count, with the member's name, in the checks of a person in a group both accepted, while the member shares. A person who is only invited, or who switched sharing off, is in no field of any call, only a name under "Not checked". The group part is never stored or logged.
- **Leaving:** `AccountOrchestrator.RemoveAsync` deletes the member's rules and clears the diet, for leaving and for removal by the admin, see [Accounts](accounts.md#leaving). The "Delete your account?" page says so ("Your food rules and diet are deleted.").
- **Backups:** the nightly copies of the database hold the rules for up to 30 days ([Backups](backups.md)).

## Data

`Users.Diet` is a nullable `INTEGER`: the catalogue's `DietLevel` (Vegan 1 or Vegetarian 2; empty for none). An ingredient breaks the diet when its level is higher than the member's, so one compare does it. The table `FoodRules` has one row per rule: `UserId`, `Kind` (`AvoidIngredient`, `DislikeIngredient` or `AvoidAllergen`), and an `IngredientId` or an `Allergen` flag. Each avoided allergen is one row, so the list query can match one flag mask. A check constraint keeps `Kind` to the three values, and two unique filtered indexes keep one row per user and allergen, and one per user and ingredient. The foreign key to `Users` cascades, but leaving keeps the `User` row, so `RemoveAsync` deletes the rules by hand. The foreign key to `Ingredients` restricts. The migration `AddFoodRules` only adds, so the release before it runs on the new schema.

## Words and access

Every text is in Dutch and English, in `FoodStrings.resx` and `FoodStrings.nl.resx` (`ResourceFileTests` checks both files have the same keys; `FoodStringsTests` checks every allergen has a name). Two texts sit with their neighbours in `Strings.resx` and `Strings.nl.resx`: the delete page's line (`DeleteFactFoodRules`) and the remove label of an ingredient chip (`RemoveIngredient`, shared with the filter panel). The strike-through always comes with a word, so no meaning rests on the line alone. The marks use the palette tokens `--danger`, `--warning`, `--warning-bg` and `--muted`, no new colours. The block's summary, the switch and the checkboxes are at least 44 px high.

## Not here yet

Dislikes in a group's extra rules, a maximum spice level, a "check the label" note for mixes such as a spice mix, a dislike on an allergen, and a mark that looks at the lines a variation adds.

## Files

- The files for a group's rules are listed in [Food rules of a group](group-food-rules.md#files), those of the pick in [Who's eating](whos-eating.md#files)
- `src/RSipe.Lib/Food/`, `src/RSipe.Lib/Recipes/IngredientName.cs`, `RecipeSummary.cs`, `RecipeQuery.cs`
- `src/RSipe.DAL/Entities/FoodRule.cs`, `src/RSipe.DAL/Entities/User.cs`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Migrations/20261210222952_AddFoodRules.cs`
- `src/RSipe.App/Food/`, `src/RSipe.App/Recipes/RecipeOrchestrator.cs` and its partial files (`RecipeOrchestrator.List.cs`, `.Lines.cs`, `.Save.cs`), `src/RSipe.App/Recipes/RecipeEndpoints.cs` (`fits`), `src/RSipe.App/Login/AccountOrchestrator.cs`, `src/RSipe.App/Program.cs`, `src/RSipe.Lib/RSipeJsonContext.cs`
- `src/RSipe.Client/Pages/FoodRulesPage.razor`, `RecipePage.razor` (the rules are applied in `RecipePage.Variations.cs`), `CookingPage.razor`, `RecipeList.razor`, `AccountPage.razor`, `DeleteAccount.razor`
- `src/RSipe.Client/Components/FoodRuleBlock.razor`, `NameInSentence.razor`, `FoodRulesNotice.razor`, `RuleLine.razor`, `FoodText.cs`, `StepText.razor`, `StepList.razor`, `CookingIngredients.razor`, `RecipeFilterPanel.razor`, `RecipeSearchBar.razor`, `IngredientFilterPicker.razor`
- `src/RSipe.Client/Services/FoodRulesStore.cs`, `AccountApi.cs`, `AccountStore.cs`, `RecipeSearchState.cs`
- `src/RSipe.Client/Resources/FoodStrings.cs`, `FoodStrings.resx`, `FoodStrings.nl.resx`, `Strings.resx`, `Strings.nl.resx`, `src/RSipe.Client/wwwroot/css/variations-and-food-rules.css` (the "Food rules" block), `src/RSipe.Client/wwwroot/css/print.css`
- `tests/RSipe.Lib.Tests/Food/`, `tests/RSipe.App.Tests/FoodRulesApiTests.cs`, `FoodRulesListTests.cs`, `FoodRulesLeaveTests.cs`, `FoodRulesMigrationTests.cs`, `FoodRulesPrivacyTests.cs`, `FoodRulesStoreTests.cs`, `FoodStringsTests.cs`, `SessionEndTests.cs`, `Support/FoodKit.cs`, `tests/RSipe.Lib.Tests/Recipes/RecipeQueryTests.cs`
