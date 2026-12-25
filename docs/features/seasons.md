# Seasons

An author can mark a recipe with one or more seasons or special days, and every member can filter on them. A recipe without one is a normal recipe.

## The values

In this order on every screen (`RecipeSeasonOrder`):

| Stored bit | English | Dutch |
|---|---|---|
| 1 | Spring | Lente |
| 2 | Summer | Zomer |
| 4 | Autumn | Herfst |
| 8 | Winter | Winter |
| 16 | Easter | Pasen |
| 32 | Sinterklaas | Sinterklaas |
| 64 | Christmas | Kerst |
| 128 | New Year's Eve | Oud en nieuw |

The app never uses today's date: a season is only a filter ([record 5](../decisions/20261222-seasons.md#5-does-the-app-use-todays-date-to-bring-this-seasons-recipes-forward)).

## In the editor

Page 1 has "Season (optional)" under Type: a button that opens one row of toggle chips, which wraps. It is closed at first, and open when the recipe has a season already (`SeasonPicker`). A recipe saves and publishes without one.

While no season is picked, the app suggests one from the recipe's ingredients (`SeasonHint`): "Season from the ingredients: summer (strawberries)." with the button "Use it". The line shows under the chips on page 1, open or closed, and on page 3 above the list of missing ingredients, because a new recipe has no ingredients yet on page 1. It sets nothing by itself.

```mermaid
flowchart TD
    Lines["The recipe's own lines<br/>(not its variations)"] --> Listed{"Ingredients on the list?"}
    Listed -->|none| Nothing["No suggestion"]
    Listed -->|"of two seasons"| Nothing
    Listed -->|"of one season"| Picked{"A season picked already?"}
    Picked -->|yes| Nothing
    Picked -->|no| Line["The line with Use it"]
```

The list is `SeasonSuggestion`, by the English catalogue name. We read in which months each one is in season in the [Voedingscentrum calendar](https://www.voedingscentrum.nl/nl/service/vraag-en-antwoord/gezonde-voeding-en-voedingsstoffen/wat-zijn-seizoensgroenten-en-seizoensfruit.aspx) (2026-12-22); which season each ingredient gets is our own pick, and butternut squash (as pumpkin) and sauerkraut are not from the calendar:

| Season | Ingredients |
|---|---|
| Spring | green asparagus, white asparagus, rhubarb |
| Summer | strawberries, cherries |
| Autumn | pumpkin, butternut squash |
| Winter | kale, brussels sprouts, sauerkraut |

A special day is never suggested. An ingredient that the admin renames loses its suggestion, and a new ingredient that is not in the catalogue yet gives none.

"Use it" goes away when pressed. On page 1 the chips open and the picked chip takes the focus. On page 3 the text "Season: Summer." takes its place and the focus.

## Where it shows

A tile "Season" ("Seasons" with more than one), after "Ready in", on the [recipe page](recipe-page.md), its loading look, [print](printing.md) and the [share page](share-links.md). The cards and the Pinned row do not show it.

## The filter

[Search and filters](search.md), on the start screen and on [Find](find.md), has "Season (any of these)" under the folded "More filters" row ([More filters](more-filters.md#the-sheet)), closed until opened, and open when a season is picked. A recipe matches with any of the picked seasons, and has to match the other filters too. Each picked season counts as one filter and has its own chip. The group shows only while a recipe on the page's list has a season, or a season is picked.

## Data and API

- `Recipes.Seasons` is one integer with the bits above, 0 for none. A value keeps its bit for good.
- The [API](recipe-api.md) sends and takes the names, such as `"Summer, Christmas"`. An unknown bit in a save gives 400, field `seasons`.
- A save without `seasons` (an app from before the field) keeps the stored value. An empty pick clears it.
- The list filter is `seasons`, the bits as one number. 0 or an unknown bit gives 400.
- A new value needs care: an app from before it cannot read an answer that names it, until it updates.
- On the device, the list text (`RecipeListText`), the [offline copies](offline-recipes.md) and a [draft kept on the device](offline-drafts.md) hold the season, so the filter and the tile work offline.

## Files

- `src/RSipe.Lib/Recipes/RecipeSeasons.cs`, `RecipeSeasonOrder.cs`, `SeasonSuggestion.cs`, `RecipeWords.cs`, `RecipeQuery.cs`, `RecipeRules.cs`, `RecipeSave.cs`, `RecipeLocalSearch.cs`, `RecipeListText.cs`
- `src/RSipe.DAL/Migrations/20261222125000_AddRecipeSeasons.cs`
- `src/RSipe.App/Recipes/RecipeOrchestrator.List.cs`, `RecipeOrchestrator.Save.cs`, `src/RSipe.App/Sharing/SharePageRenderer.cs`, `SharePageText.cs`
- `src/RSipe.Client/Components/SeasonPicker.razor`, `SeasonHint.razor`, `RecipeTiles.razor`, `RecipeFilterPanel.razor`, `RecipeSearchBar.razor`
- `src/RSipe.Client/Services/RecipeSearchState.cs`, `RecipeDraft.cs`, `StoredForm.cs`, `DeviceView.cs`
- `src/RSipe.Client/Pages/Editor/EditBasics.razor`, `EditSteps.razor`
- `tests/RSipe.Lib.Tests/Recipes/RecipeSeasonsTests.cs`, `SeasonSuggestionTests.cs`, `tests/RSipe.App.Tests/RecipeSeasonsApiTests.cs`, `RecipeSeasonsMigrationTests.cs`, `SeasonSuggestionSeedTests.cs`, `SeasonMarkupTests.cs`, `DeviceRecipeTests.cs`, `SearchFilterApiTests.cs`
