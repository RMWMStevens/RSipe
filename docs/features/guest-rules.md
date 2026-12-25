# Guest rules

A guest without an account has no [food rules](food-rules.md). The list's [Diet, Without allergens](diet-and-allergen-filters.md) and Leave out filters stand in for them: a recipe opened from a card while one is on checks them too, a week plan meal can keep them, and the shopping list swaps for them. They hold no name.

## What the member sees

- **A recipe opened from a card** while a guest filter is on checks the filters next to the rules of who is eating: the warnings, the [fitting variation](food-rules.md#what-the-member-sees), the [swaps](swaps.md), [cooking mode](cooking-mode.md) and "Add to shopping list". The food rules block says "Also checked, from your filters:" with a chip per rule. A chip's cross stops that rule for this recipe only and leaves the filter on; a later tap on the card counts it again. A line's reason reads "(your filters)". While guest rules are checked, the line under the variation picker reads "Shown as Vegan for the rules checked here" (with "(by Bo)" for a contributed one).
- **Opened any other way** (pinned, the week plan, the shopping list, a link, no filter on), a recipe takes nothing from the filters.
- **The meal form** ([week plan](week-plan.md)), opened from such a recipe, shows "Guests" with the same chips and says that everyone who sees the plan can read them. What is left at Save is kept with the meal. A rule stopped on the recipe page is not in the form.
- **The meal** shows "Guests: vegan, no nuts" on its cooking day. Edit shows the chips and can remove them. The recipe opened from the meal checks its guest rules ("Also checked, for the meal's guests:", reason "(guests)"), also in cooking mode, after a timer tap and after a reload. While the meal can't be read, a warning says so, with Try again.
- **Remove and Undo** bring the guest rules back, except an ingredient that the member who removes the meal may not see ([Data and API](#data-and-api)). A second add of the recipe on the same day says that the meal is there already and changes nothing.
- **The shopping list** sums a recipe's lines with the guest rules of the meals it was added for, or of the filters when it was added from the recipe page. When one recipe is on the list for two meals, the rules of both count. Added from a recipe opened from a meal, the list follows the meal, also a rule stopped on that page; to drop it there, remove it from the meal. While a meal can't be read, a warning says so, with Try again.

Not here: guests in [Who's eating](whos-eating.md), guest rules added to a meal by hand or from the week page's "+", and the [At home](at-home.md) page's week button.

## How a recipe knows how it was opened

The address says it, never a rule: `?guests=1` for a card opened while a filter is on, `?meal={id}` for a meal. `GuestRulesStore` holds the rules in memory per recipe, and a page uses them only when its address says so.

```mermaid
flowchart TD
    Card["Card tapped with a filter on"] -->|"?guests=1"| Page["Recipe page or cooking mode"]
    Meal["Meal link"] -->|"?meal={id}"| Page
    Page -->|"meal marker"| Get["GET /api/v1/week/meals/{id}"]
    Get --> Store["GuestRulesStore"]
    Card --> Store
    Store --> Check["CheckedFoodRules.Guests: warnings, variation, swaps"]
```

- A reload of a card-opened recipe drops the filter checks: the rules were only in memory, and the filters are off at each start.
- A timer tap, Back from the variation form and Close in the editor open the recipe the way it was last opened while the app runs, so one last opened from Pinned takes no guest rules. After a reload they know it again once the recipe was opened from the card or meal.

## The checks

`GuestRules` (`RSipe.Lib.Food`) is a diet (vegan, vegetarian or pescatarian), allergens and catalogue ingredients. `Stricter` makes the merged [food rules](food-rules-details.md) as strict as the guests too, so every check, swap and variation pick reads one set. A line flagged only for guests gets the reason "your filters" or "guests". A diet the member already has is not repeated.

## Data and API

| Where | Holds |
|---|---|
| `PlannedMeals.GuestDiet`, `GuestAllergens` | The meal's diet and allergen flags, null for none |
| `PlannedMealGuestIngredients` | `MealId`, `IngredientId`, unique per meal |
| `localStorage` `rsipe.shopping-guests` | Per recipe on the [shopping list](shopping-list.md): the ids of its meals with guests, or the filter rules it was added with |

- `WeekMeal.Guests` is in every meal answer; `GET /api/v1/week/meals/{id}` gives one meal. Both follow [who may read the plan](week-plan.md#who-may-do-what): anyone else gets 404.
- `WeekMealRequest.Guests`: null keeps the stored rules, so an older app's edit keeps them; empty rules clear them, but for an ingredient the caller may not see (unchecked, used only in another member's draft), which stays. An unknown diet, allergen or ingredient, or more than 50 ingredients, is 400.
- [Replacing an ingredient](admin-ingredients.md) moves it in the meals' guest rules.
- The migration `AddMealGuestRules` only adds, so the release before still runs ([migrations](../migrations.md)).

## Privacy

A rule can be health data.

- No log or trace holds one, on the server or in the app.
- On the server it is on the meal, without a name, and goes with the meal (removed, or swept 12 months after its last day).
- On the device the recipe page's rules are in memory only. The shopping list is the one thing stored: the filter rules of a recipe added from its page, without a name, removed with the recipe, with "Clear list" and at sign-out ([record 20 of Food rules](../decisions/20261210-food-rules.md#20-what-does-the-shopping-list-remember-of-the-filters)). For a meal it stores the meal's id only.

## Files

- `src/RSipe.Lib/Food/GuestRules.cs`, `CheckedFoodRules.cs`, `FoodRuleCheck.cs`, `FoodRuleReport.cs`, `OtherReason.cs`
- `src/RSipe.Lib/Shopping/ShoppingGuests.cs`, `src/RSipe.Lib/Week/WeekShopping.cs`
- `src/RSipe.Client/Services/GuestRulesStore.cs`, `ShoppingStore.cs`, `Components/GuestChips.razor`, `GuestRulesNotice.razor`, `FoodRuleBlock.razor`, `WeekMealForm.razor`, `WeekMealRow.razor`, `RecipeCardList.razor`
- `src/RSipe.Client/Pages/RecipePage.Guests.cs`, `CookingPage.razor`, `ShoppingPage.Guests.cs`
- `src/RSipe.App/Week/`, `src/RSipe.DAL/Entities/PlannedMealGuestIngredient.cs`
