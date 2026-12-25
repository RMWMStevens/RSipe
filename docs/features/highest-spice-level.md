# Highest spice level

A member says how spicy their food may be at most, and RSipe warns on a recipe that is spicier, for everyone eating. The level is the one the recipe's author picked ([More filters](more-filters.md)). A recipe without a level gives no warning, also with hot ingredients.

## What the member sees

- **The field** "Spice, at most" ("Pittig, hoogstens") stands under Diet on the [food rules page](food-rules.md) and in a group's [extra food rules](group-food-rules.md): No limit (the default), Not spicy, Mild or Medium. There is no "Hot": that is the same as no limit.
- **The recipe page and cooking mode:** the food rules block starts open and says "Too spicy (Hot): for you (at most Mild), Anna (at most Not spicy)". It names everyone whose limit is passed, and the group for its extra rule ("rule of group {name}"). With hot ingredients in the lines shown, a second line says "Hot ingredients: red chilli, sambal oelek. Use less, or leave them out." The ingredient lines and steps get no mark.
- **Variations and swaps:** the recipe's level counts for every variation. Within the limit, a variation with the code Spicy gets the line "Check how spicy this is: the level is that of the original recipe, and this variation is marked Spicy." The limit never opens a variation.
- **The cards** (the start screen, Find and [At home](at-home.md)):

| Avoided lines left, after the variation and swaps | Above the limit | Card |
|---|---|---|
| one or more | yes or no | "Breaks your food rules" |
| none | yes | "Too spicy" ("Te pittig"), with the warning icon |
| none | no | as [without a limit](food-rules.md#what-the-member-sees) |

- **Fits my food rules,** the "Suggested" order and the [offers](offers.md) page leave out a recipe above the limit, also when swaps or a variation solve its other problems. The switch shows for a member whose only rule is a limit, their own or of someone eating.
- **The group page** shows a person's limit with their rules: "at most Mild".

## Who counts

The lowest limit of everyone eating: the member, each accepted person who shares their rules, and the group's extra rules ([Who's eating](whos-eating.md)). A person who does not share, or has not accepted the invite, counts for nothing, as with every rule.

```mermaid
flowchart LR
    Mine["My limit"] --> Low
    Others["Limits of the people eating who share"] --> Low
    Extra["The group's extra limit"] --> Low["FoodRuleMerge.Lowest"]
    Low --> Warning["SpiceWarning: who, hot ingredients, Spicy variation"]
    Level["The recipe's level"] --> Warning
    Warning --> Block["FoodRuleBlock"]
    Low --> List["Recipe list: mark, Fits filter"]
    Level --> List
```

A limit alone is no rule about ingredients (`FoodRules.HasAvoidRules` is false): no swaps are made for it, the shopping list does not wait for the swaps, and no notice about swaps that failed to load shows. A [dislike](food-rules.md#what-each-line-gets) never touches "Fits"; a limit does, so it counts as an avoid rule there.

## The list

`GET /api/v1/recipes` reads the lowest limit with the other rules (`RuleLookup.SpiceMax`). With `fits=1` the query keeps the recipes at or below it, and those without a level. A recipe above it gets `breaksRules`, no `fitsWithSwaps` and no `fitsWithVariation`, after [the other marks](food-rules-details.md#the-lists-marks) are worked out. `onlyTooSpicy` (left out of the JSON when false) says that the spice is all that is left, so the card says "Too spicy". The mark of the [diet and allergen filters](diet-and-allergen-filters.md#the-mark-on-the-card) (`filterFit`) is about those filters alone, so it stays beside it. An app from before the field says "Breaks your food rules" until it updates. The copy of the list on the device has no marks.

## Data

`Users.SpiceMax` and `Groups.SpiceMax` are nullable `INTEGER` columns with the `RecipeSpice` value (Not spicy 1, Mild 2, Medium 3); empty is no limit. The migration `AddSpiceLimit` only adds them, so the release before it runs on the new schema.

`spiceMax` is in the rules that `GET /api/v1/me/food-rules`, `GET /api/v1/groups/{id}/food-rules` and `GET /api/v1/me/checked-food-rules` give. In a `PUT`, a missing or `null` field keeps the stored limit (an older app sends none), `"None"` clears it, and `Hot` or an unknown value gives 400 with nothing saved.

The limit is shared by the same switch as the other rules ([Food rules](food-rules.md#what-the-member-sees)), is in memory only on the device, and is cleared when the member leaves. The level is in no log, span or metric; what the shape of a query shows is in [Privacy](food-rules-details.md#privacy).

## Files

- `src/RSipe.Lib/Food/SpiceWarning.cs`, `FoodRuleReport.cs`, `FoodRuleMerge.cs`, `FoodRules.cs`, `FoodRulesSave.cs`, `GroupFoodRulesSave.cs`, `FoodRulesRules.cs`, `GroupPersonRules.cs`, `GroupFoodRulePart.cs`, `src/RSipe.Lib/Recipes/RecipeSummary.cs`, `SpiceSuggestion.cs`
- `src/RSipe.App/Food/RuleLookup.cs`, `GroupRuleSource.cs`, `FoodRulesOrchestrator.cs`, `src/RSipe.App/Groups/GroupFoodRulesOrchestrator.cs`, `src/RSipe.App/Recipes/RecipeOrchestrator.List.cs`, `src/RSipe.App/Login/AccountOrchestrator.cs`
- `src/RSipe.Client/Components/FoodRuleFields.razor`, `FoodRuleBlock.razor`, `GroupPeopleRules.razor`, `RecipeCardList.razor`, `AtHomeRecipeList.razor`, `RecipeFilterPanel.razor`, `RecipeText.cs`, `src/RSipe.Client/Pages/FoodRulesPage.razor`, `GroupPage.razor`, `RecipePage.Variations.cs`, `CookingPage.Loading.cs`
- `src/RSipe.DAL/Entities/User.cs`, `Group.cs`, `src/RSipe.DAL/Migrations/20261225042030_AddSpiceLimit.cs`
- `tests/RSipe.App.Tests/SpiceLimitApiTests.cs`, `SpiceLimitMarkupTests.cs`, `SpiceLimitMigrationTests.cs`, `tests/RSipe.Lib.Tests/Food/SpiceWarningTests.cs`
