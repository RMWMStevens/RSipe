# Sorting

The start screen and the [Find page](find.md) order their recipe lists on the device, each with its own pick kept across visits. The button and its sheet are described in [Pins and views](pins-and-views.md#what-the-user-sees).

## The options

| Option | Order |
|---|---|
| Suggested | Only what fits everyone eating. What someone eating had in the last 4 weeks goes to the bottom; above it the fewest dislikes first, then the best rated (no rating counts as 3), then what nobody eating has had, or had longest ago, then newest ([Who's eating](whos-eating.md#suggested), [Ratings](ratings.md), [Cooked meals](cooked-meals.md)). |
| Recent | The member's last opening first. A recipe the member did not open in the last 12 months comes last (once the sweep has run). |
| Newest (the default) | Newest first: by publish time, and by creation time for a draft. |
| Oldest | The reverse of Newest. |
| Popular | Most views in the last 12 months first ([Pins and views](pins-and-views.md#views)). |
| Best rated | The highest average of Would make again first, then the most ratings, then newest; a recipe without a rating comes last ([Ratings](ratings.md)). |
| A to Z, Z to A | By name, with accents and capitals ignored (`TextNormalizer`). |
| Time, shortest first and longest first | By the ready-in time. A recipe without one comes last in both. |

- A tie falls back to newest first (the later `Id` first). Oldest uses the earlier `Id` first.
- With search words, the recipes that hold every word in their name come first, then the sort applies inside each group, see [Search and filters](search-api.md#how-a-search-is-matched).
- The server answers newest first, with the data the sort needs. `RecipeSorter` (in the Lib) orders on the device, so a pick needs no call ("Suggested" also loads the food rules, to say when they fail). The pick is in `localStorage` under `rsipe.sort`, as the option's name, and an unknown or missing value means Newest. The Find page keeps its own pick under `rsipe.find-sort` (`FindSortChoice`), and an unknown or missing value there means Popular. Signing out keeps both: they hold no personal data.
- The list copy on the device (`RecipeListText`, version `v8`: the start screen's recipes, the member's own, the pinned and added ones and those of their groupmates) holds each recipe's listed time, views, last opening, pin time, and rating average and count, so the first render sorts without HTTP or JSON, see [Fast start](../fast-start.md). The food marks, the dislike counts and the last day eaten (`RecipeSummary.LastDayEaten`, [Cooked meals](cooked-meals.md)) are not in the copy: they stay in memory, and without a fresh answer "Suggested" falls back to newest.

## Files

- `src/RSipe.Lib/Recipes/RecipeSortBy.cs`, `RecipeSorter.cs`, `src/RSipe.Client/Components/RecipeSortMenu.razor`, `src/RSipe.Client/Services/RecipeSortChoice.cs`, `FindSortChoice.cs`
- Tests: `tests/RSipe.Lib.Tests/Recipes/RecipeSorterTests.cs`, `tests/RSipe.App.Tests/RecipeSortChoiceTests.cs`
