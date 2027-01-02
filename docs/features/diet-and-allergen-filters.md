# Diet and allergen filters

On top of [Search and filters](search.md): two filters in the sheet, **Diet** ("Dieet") and **Without allergens** ("Zonder allergenen"). They are about one search, not about the member: they change no [food rule](food-rules.md) and are off at each start. Authors label nothing; the filters read the labels of the [ingredient catalogue](admin-ingredients.md).

## The sheet

Under Ready in:

- **Diet:** one pick of Vegan, Vegetarian or Pescatarian ("Vegan", "Vegetarisch", "Pescotarisch") as toggle chips; a second tap on the picked chip clears it. A stricter recipe matches too: a vegan recipe shows under Vegetarian and Pescatarian.
- **Without allergens:** a folded row with the picked names as its hint; it opens to the 14 allergens as chips, and it is open when the sheet opens with one picked. A recipe matches when it has none of the picked ones.
- The line "Recipes with an ingredient without a label are left out." ("Recepten met een ingrediënt zonder label blijven weg.").

The diet counts as one filter, and each allergen as one. Each has its own chip under the title line: "Vegan", "Without milk" ("Zonder melk").

## What matches

The two filters are checked together, as one set of rules, apart from the food rules of who is eating. A recipe matches when one version of it keeps to them:

1. The version is the [variation](food-rules.md) that would open for these rules (`FitVariation`), else the recipe as written. Variation codes exist for vegan, vegetarian, gluten free and dairy free only, so nothing opens for Pescatarian or for another allergen. A variation that needs an update never counts.
2. In that version, every line that breaks the filters needs a fitting [swap](swaps.md) of the catalogue.
3. Every line needs the labels the filters look at: a diet for Diet, the allergens for Without allergens. A line without one leaves the recipe out. "Fits my food rules" does the opposite and keeps such a recipe.

The labels and the variation codes can be wrong: the filters are an aid, not a guarantee.

```mermaid
flowchart TD
    A[Recipe] --> V{A variation opens for the filters?}
    V -->|yes| L[Its lines]
    V -->|no| W[The lines as written]
    L --> C
    W --> C{Each line has the labels,<br/>and passes or has a swap?}
    C -->|no| Out[Left out]
    C -->|yes| In[Listed, with what it takes]
```

## The mark on the card

A listed recipe that needs a variation says "Fits with a variation" ("Past met een variant"), one that needs swaps only "Fits with swaps" ("Past met vervangers"), in the look of the food rules mark. A card has one such mark for the food rules and the filters together, and a variation wins over swaps. A recipe that breaks the member's food rules and fits only the filters shows "Breaks your food rules" beside it, or "Too spicy" when the [spice limit](highest-spice-level.md#the-list) is all that is left.

A recipe opened from a card while a filter is on checks the filters too, as [guest rules](guest-rules.md). Opened any other way, it follows the food rules alone.

## Offline

The list kept on the device has no ingredients, so after a failed search the two filters are not applied and the status says "Some filters are off." ([Search on the device](search-on-device.md)).

## How the server does it

`GET /api/v1/recipes` takes `diet` and `allergens` ([matching and API](search-api.md#api)) and marks a summary with `filterFit`: 1 swaps, 2 variation, left out when nothing is needed. `RuleLookup.ForFilterAsync` builds the rules of the filters. The list query drops, in SQL, the recipes with a blocking line and no variation that could open. It also says of each recipe whether it has a breaking or blocking line as written. After the query, `WithFilterFitAsync` judges those recipes, the ones with a variation by `FitVariation.CheckFilter`. Without the two parameters, the list runs as before. Apache's access log holds the query string, so the picks too ([Logging](logging.md#what-is-never-sent)).

## Files

- `src/RSipe.Lib/Recipes/RecipeQuery.cs`, `RecipeSummary.cs`, `RecipeFilterFit.cs`, `RecipeLocalSearch.cs`, `src/RSipe.Lib/Food/FitVariation.cs`
- `src/RSipe.App/Food/RuleLookup.cs`, `src/RSipe.App/Recipes/RecipeOrchestrator.List.cs`, `RecipeOrchestrator.Fit.cs`, `RecipeEndpoints.cs`
- `src/RSipe.Client/Components/RecipeFilterPanel.razor`, `FoldRow.razor`, `RecipeSearchBar.razor`, `RecipeCardList.razor`, `RecipeCardMarks.razor`, `src/RSipe.Client/Services/RecipeSearchState.cs`
- `tests/RSipe.App.Tests/VariationFitListTests.cs`, `FoodFitsMarkupTests.cs`, `tests/RSipe.Lib.Tests/Recipes/RecipeQueryTests.cs`, `RecipeSummaryMarkTests.cs`, `RecipeLocalSearchTests.cs`
