# Food rules

A member says what they avoid or don't like: a diet, the [highest spice level](highest-spice-level.md), allergens and single ingredients. RSipe then warns on a recipe, in cooking mode and on the recipe list, and can pick a fitting variation. Only the member can change their rules. They are private until the member accepts a group: then the others in it see them with the member's name, in their warnings and on the group page, unless the member switches sharing off (the checkbox below). The page says "An aid, not a guarantee: always read the package too.", with an (i) that adds they are only as good as the labels of the ingredients ([Short texts and the info button](info-button.md)).

On a wide window the form itself is two equal columns ([Wide layout](wide-layout.md#the-other-pages)).

## What the member sees

```mermaid
block-beta
    columns 3
    back["‹ Back"] title["Food rules"]:2
    diet["Diet: (•) None  ( ) Vegetarian  ( ) Vegan"]:3
    spice["Spice, at most: (•) No limit  ( ) Not spicy  ( ) Mild  ( ) Medium"]:3
    allergens["Avoid, allergens: [ ] Gluten [x] Milk [ ] Eggs … (14 checkboxes)"]:3
    avoid["Ingredients you avoid: Add an ingredient + chips"]:3
    dislike["Don't like: Add an ingredient + chips"]:3
    share["[x] Share my food rules with my groups: Your groups then see your rules, with your name.   (i)"]:3
    note["An aid, not a guarantee: always read the package too.   (i)   [ Save ]"]:3
```

- **The page** is `/app/account/food-rules`, behind a row on the account page for every member. It loads the rules and the catalogue (the [ingredient list](offline-drafts.md#the-ingredient-list)) when it opens, and saves everything in one call. After a save the "Save" button shows a check mark and "Saved" for 2 seconds, and a hidden status region says "Your food rules are saved." until the next change ([Save button](save-button.md)); a failed save shows a line and the button stays "Save". The [group page](groups.md#the-pages) uses the same controls (`FoodRuleFields`).
- **Who's eating:** the checks below use the member's rules and the rules of the others eating together: the [Who's eating](whos-eating.md) pick, or without one the default group. A warning from a rule that is not the member's names the person ("milk: Anna", "Ben's diet") or the group ("rule of group {name}"), and their dislikes are named too. How it is built is in [Food rules of a group](group-food-rules.md).
- **Sharing with groups:** a checkbox under the pickers, "Share my food rules with my groups", on by default (`Users.ShareFoodRules`). It is saved with the rules (`shareWithGroups` in `PUT /api/v1/me/food-rules`; left out or `null` keeps the stored value, so an older client cannot switch it). It covers dislikes too. Under the checkbox, "Your groups then see your rules, with your name.", with an (i) that says who sees what and what Off does. Off: the member's rules and dislikes are in nobody else's checks, and the others see "Not checked: {name} does not share their food rules". The member's own checks do not change. It is a setting of the account, so it holds on every device.
- **Remember what I ate:** a second checkbox under it, on by default (`Users.RememberWhatIAte`), saved with the rules the same way (`rememberWhatIAte`). The note under it says ""Cooked" is kept for 12 months." An (i) beside it opens the detail: the recipe and the day are kept for the week plan's tick, to suggest what the member has not had in a while, for the ["Last cooked" filter](more-filters.md#last-cooked), so nothing is taken off [At home](at-home.md) twice, and for [Statistics](statistics.md), where the group sees how often a recipe was cooked, without names. Off: the member's cooked rows are deleted at once, in the same transaction, and nobody can mark them; the Cooked sheet names them as not keeping what they ate. It is independent of the sharing switch: who ate follows [Who's eating](whos-eating.md), not whose rules count. See [Cooked meals](cooked-meals.md).
- **Diet:** None, Vegetarian or Vegan. Vegetarian avoids fish and meat; Vegan avoids everything that is not vegan.
- **Spice, at most:** a level above which a recipe warns: [Highest spice level](highest-spice-level.md).
- **Avoid:** any of the 14 EU allergens, and catalogue ingredients. **Don't like:** catalogue ingredients only. An ingredient is in at most one list, and the two lists hold at most 50 ingredients together; a full list says so and offers no more. The pickers are those of the [search filters](search.md#what-the-user-sees), and tell a screen reader the same.
- **The recipe page** shows, above the ingredients, a collapsible block for the picked variation. It starts open while a line is avoided or swapped, the recipe is [too spicy](highest-spice-level.md#what-the-member-sees) or its variation has the note about Spicy, its swaps are turned off, or a person eating is not checked. Its lines are "Leave out: cumin (your rule), butter (milk)", "Check: pesto. Their labels are not known yet." and, quietly, "You don't like: mushrooms". Each line of the list has a word before it: "avoid" (and the line is struck through), "check" or "don't like" (no strike-through). In a step, the name of an avoided ingredient is struck through, with a hidden "(avoid)" for a screen reader. The rules of the others eating count too, also for a member without rules. [Guest rules](guest-rules.md) show the block too, and it starts open. With no rules at all and no guests, the member sees no block and no strike-through, unless a person eating with them ([Who's eating](whos-eating.md)) has not accepted or does not share: then the block holds a "Not checked" line for each.
- **A fitting variation** opens on its own when the page opens without `?variation=` in the address, the original has an avoided line, and a variation fits: one of the author's first, in the author's order, else a [contributed](contributed-variations.md) one, the member's own first, each in the best-rated order the server sends. A contributed variation marked "Needs an update" never opens on its own. A line under the picker says "Shown as Vegan for your food rules", and for a contributed one "Shown as Vegan (by Bo) for your food rules" (the name in a span with its own language when that is not the app's, the maker's name as plain text, `NameInSentence`); with [guests](guest-rules.md) it ends "for the rules checked here". Picking Original, or removing a variation the member contributed (the page then shows Original), keeps Original for that recipe, also when the page opens again (coming back from cooking mode or a timer), until the member picks a variation, picks "Show swaps", opens or saves the food rules page, changes who's eating, or the session ends: `FoodRulesStore` holds the pick in memory. "Show without swaps", on the recipe page and in cooking mode, only drops the [swaps](swaps.md) (a second set in the store, `SwapsTurnedOff`) and keeps the variation. Cooking mode and the timers follow the variation shown, as for any pick.
- **Cooking mode** shows the same block and marks on the ingredients screen and, in the [wide layout](wide-layout.md), beside each step, and above the text of a step that names an avoided ingredient: "Leave out cumin". Ticking a struck line works as for any line.
- **The recipe list**, and the recipes on [At home](at-home.md), mark a card whose recipe breaks the rules as written or is above the [spice limit](highest-spice-level.md#what-the-member-sees). The mark says what the recipe page shows:
  - "Fits with a variation" ("Past met een variant"): the page opens a fitting variation, and every line still avoided there has a fitting [swap](swaps.md).
  - "Fits with swaps": no variation opens, and every breaking line has a fitting swap.
  - "Too spicy" ("Te pittig"), with a warning icon: the recipe is above the spice limit, and no avoided line is left after the variation and swaps. It comes before both "Fits" marks ([Highest spice level](highest-spice-level.md#what-the-member-sees)).
  - "Breaks your food rules", with a warning icon: every other case, also when the variation that opens keeps a line that no swap fits.

  Both "Fits" marks have a two-arrows icon. The filters sheet has a switch "Fits my food rules" for a member with a diet, an avoid rule or a [spice limit](highest-spice-level.md), or with such rules among the others eating. On, the list leaves out the "Breaks your food rules" cards, and the "Too spicy" ones. It is a chip, counts as one filter, is `fits=1` in the API, and is off at each start like the other filters. How the server works this out: [The list's marks](food-rules-details.md#the-lists-marks). The [diet and allergen filters](diet-and-allergen-filters.md#the-mark-on-the-card) add "Fits" marks of their own.
- **When the rules can't be loaded:** every check acts as if the member has no rules, so the recipe page and cooking mode's ingredients screen show a box where the block sits: "No warnings: your food rules could not be loaded." (Dutch: "Geen waarschuwingen: je voedselregels zijn niet geladen."), with a "Try again" button. The shopping page shows the same box with "No swaps in this list: your food rules could not be loaded." (`FoodRulesNotice` with `ForShopping`). It is the warning look of the editor's notices (`.notice notice-warning`, `role="alert"`, contrast as in [Looks and palettes](palettes.md)) and is left out of print. Try again loads the rules again; the box goes and the marks show when it works. It also loads again by itself when the app finds the API reachable again (`FoodRulesNotice`). The box shows only when no rules were loaded in this sign-in: after a change to a group the old rules stay in use, so a failed reload shows nothing. The filters sheet's "Fits my food rules" switch stays hidden while the rules are missing. A 401 shows no box: the session ends instead ([Accounts](accounts.md#the-app)). [Roel's decision](../decisions/20261210-food-rules.md#7-where-does-the-notice-for-a-failed-food-rules-load-show-and-how).
- **Not on paper, not on the share page:** the block, the words, a cooking step's "Leave out" line and the "Shown as" line are left out of print, and the strike-throughs are cancelled. The share page at `/r/{code}` has no member, so it shows none of this.
- **Swaps:** after the fitting variation is picked, each line that is still avoided is swapped for the first fitting [swap](swaps.md) of the catalogue and marked with a star. "Show without swaps" turns them off. The block lists the swaps. The Print row and the share page show the recipe as written; Ctrl+P keeps the swaps.
- **Not the diet and allergen icons:** the row of [diet and allergen icons](diet-and-allergen-icons.md) never reads the rules. A chip for an allergen the member avoids looks like any other, on the recipe page and in cooking mode.
- **Not on the shopping list:** the [shopping list](shopping-list.md) shows no food rule marks. "Add to shopping list" keeps the variation shown, also one the page opened on its own for the rules, and whether the swaps were on; the page sums the lines with the member's swaps on top, and keeps none of the member's rules on the device ([Variations and swaps](shopping-list-amounts.md#variations-and-swaps)).
- **Guests:** the list's filters are checked next to these rules on a recipe opened from a card, and can stay with a week plan meal ([Guest rules](guest-rules.md)).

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
    Rules --> Fit["FitVariation"]
    Fit --> Page["Recipe page picks a variation"]
    Fit --> List["Recipe list: mark and filter"]
```

- **The fitting variation** (`FitVariation`, the same pick for the recipe page, the shopping list and the list's mark): the code of a variation must match the rules (Vegan for a vegan diet; Vegetarian or Vegan for a vegetarian diet; Gluten free for avoided gluten; Dairy free for avoided milk), and its lines must give fewer avoided lines than the original. Nothing is picked when the original has no avoided line. The author's variations come first, in the author's order; then the [contributed](contributed-variations.md) ones, the member's own (`IsMine`) first, each in the order the server sent (best rated first). A contributed variation marked "Needs an update" is skipped, also for its maker, the recipe's author and the admin, who still see it in the picker.
- **Names in steps** (`FoodRuleReport.StrikesIn`): the same matching as the amounts in steps (`IngredientMentions`), over every shown ingredient, and only the names of avoided ones are struck. The longest name wins, so "coconut milk" is not struck for an avoided "milk". The match follows the catalogue names and plurals in either language, and the ingredient's [short words](ingredient-coverage.md#short-words) ("boter" for roomboter).

## On the device, API, privacy and data

The device keeps the rules in memory only, never in `localStorage`, because they can hold health data. The one exception is the guest filters of a recipe on the shopping list ([Guest rules](guest-rules.md#privacy)). The calls, what is logged and the tables are in [Food rules: device, API, privacy and data](food-rules-details.md).

## Words and access

Every text is in Dutch and English, in `FoodStrings.resx` and `FoodStrings.nl.resx` (`ResourceFileTests` checks both files have the same keys; `FoodStringsTests` checks every allergen has a name). Some texts sit with their neighbours in `Strings.resx` and `Strings.nl.resx`: the delete page's line (`DeleteFactFoodRules`), the group page's texts and the remove label of an ingredient chip (`RemoveIngredient`, shared with the filter panel). The strike-through always comes with a word, so no meaning rests on the line alone. The marks use the palette tokens `--danger`, `--warning`, `--warning-bg` and `--muted`, no new colours. The block's summary, the switch and the checkboxes are at least 44 px high.

## Not here yet

Dislikes in a group's extra rules, a spice level per variation, a "check the label" note for mixes such as a spice mix, and a dislike on an allergen.

## Files

- The files for a group's rules are listed in [Food rules of a group](group-food-rules.md#files), those of the pick in [Who's eating](whos-eating.md#files)
- `src/RSipe.Lib/Food/` (the pick is in `FitVariation.cs` and `FitCandidate.cs`), `src/RSipe.Lib/Recipes/IngredientName.cs`, `RecipeSummary.cs`, `RecipeQuery.cs`
- `src/RSipe.App/Recipes/RecipeOrchestrator.Fit.cs`, `src/RSipe.Client/Components/RecipeCardList.razor`, `RecipeCardMarks.razor`, `AtHomeRecipeList.razor`, `FoodMarkIcon.razor`
- The files of the device store, the API and the tables are in [Food rules: device, API, privacy and data](food-rules-details.md#files)
- `src/RSipe.Client/Pages/FoodRulesPage.razor`, `RecipePage.razor` (the rules are applied in `RecipePage.Variations.cs`, the "Shown as" line in `RecipePage.State.cs`), `CookingPage.razor`, `RecipeList.razor`, `AccountPage.razor`, `DeleteAccount.razor`
- `src/RSipe.Client/Components/FoodRuleBlock.razor`, `NameInSentence.razor`, `FoodRulesNotice.razor`, `RuleLine.razor`, `FoodText.cs`, `StepText.razor`, `StepList.razor`, `CookingIngredients.razor`, `RecipeFilterPanel.razor`, `RecipeSearchBar.razor`, `IngredientFilterPicker.razor`
- `src/RSipe.Client/Resources/FoodStrings.cs`, `FoodStrings.resx`, `FoodStrings.nl.resx`, `Strings.resx`, `Strings.nl.resx`, `src/RSipe.Client/wwwroot/css/variations-and-food-rules.css` (the "Food rules" block), `src/RSipe.Client/wwwroot/css/print.css`
- `tests/RSipe.Lib.Tests/Food/`, `tests/RSipe.App.Tests/FoodStringsTests.cs`, `FoodShownAsMarkupTests.cs`, `FoodFitsMarkupTests.cs`, `VariationFitListTests.cs`
