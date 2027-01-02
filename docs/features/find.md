# Find recipes

The start screen lists "my recipes" only: the member's own recipes, the ones they pinned or added and those of the people in their [groups](groups.md) (see [Recipes](recipes.md#the-start-screen-and-fast-start)). A "Find recipes" button under its list on a phone, and in its title row on a wide screen, opens the Find page, `/find`, which lists the published recipes of everyone else: the members who share no group with the member (a recipe of one of them that the member added is on the start screen and here). It uses the same [search and filters](search.md) as the start screen, over its own list. On a window of 840 x 480 px or more the page is up to 72rem wide, with a search and filter sidebar beside written-out recipe rows ([Wide layout](wide-layout.md#home-find-and-offers)).

```mermaid
flowchart LR
    Home["Start screen: my recipes and my groups'"] -->|"Find recipes button"| Find["Find page: recipes of everyone else"]
    Find -->|"Back (to Recipes)"| Home
    Find -->|"a card, ?from=find"| Recipe["Recipe page"]
    Recipe -->|"Back (to Find recipes)"| Find
    Home -->|"a card"| Recipe
    Recipe -->|"Back (to Recipes)"| Home
```

- **Title line:** Back (to the start screen) and the title "Find recipes" (`FindTitle`: "Zoeken" in Dutch) with the number of recipes, "Find recipes (12)" (with a two-digit number the English title takes two lines at 320 and 360 px and one at 390 px, the Dutch one stays on one line: Edge on Windows, 22 Dec 2026). On a phone the Filters and search buttons follow (the start screen's order), once the list has a recipe or a search is on, and only while the app is online. On a wide screen they move to the sidebar. There is no "New" button.
- **The list:** the published recipes of members who share no group with the member, loaded from the server with `by=others` each time the page opens ([API](search-api.md#api)). Nothing of it is kept on the device. The cards on a phone and written-out rows on a wide screen, the [count in the title](search.md#what-the-user-sees) and the sort button work as on the start screen, with the author on every row. There is no Pinned row. On a phone the line above the cards holds the sort button only; on a wide screen the sidebar holds the search field, sort, quick filters and More filters.
- **Sort:** its own pick, kept in `localStorage` under `rsipe.find-sort`, and "Popular" until the member picks another. The start screen keeps `rsipe.sort` and starts on "Newest". See [Sorting](sorting.md). "Suggested" works here too ([Who's eating](whos-eating.md#suggested)): Find has no Who's eating button on either layout, so it follows the pick made on the start screen.
- **Cook filter:** the first group of the filters sheet, with the chips Everyone and One cook. "One cook" shows a list of the members with at least one published recipe (`GET /api/v1/recipes/cooks`: without the member, without the members of the member's groups, whose recipes are on the start screen, and without members who left), starts with the first one, and shows only when there is a cook. It counts as one filter. The sheet loads the cooks only on the Find page. The other filters work as on the start screen. There is no Status group, because the list holds published recipes only.
- **Search:** its own state (`FindSearchState`) and the same search box and 300 ms pause. With no list on the device it has no name matches before the server answers: the cards of the last answer stay until the server does. A failed search shows "Can't search right now. Try again in a moment." and no cards, and runs again when the [connection state](connection.md)'s health check reaches the API again (`ApiStatus.Changed`), and after 2, 5, 15 and 30 seconds, then every 60 (`RetryLoop`), until it works.
- **From the start screen:** a search text typed there goes along when the member presses the button: the Find page opens its search box with it.
- **No connection:** the page shows "Finding recipes needs a connection." instead of a list, and loads the list by itself when the health check reaches the API again (`ApiStatus.Changed`). A list call that fails while the API is reachable is loaded again on the same schedule as the search; with no list yet, the page says "Can't load the recipes right now. Try again in a moment." meanwhile. With no published recipe from outside the member's groups it says "No recipes from people outside your groups yet."
- **A 401** ends the session as on every recipe call (`AccountStore.SessionEndedAsync`) and goes to the start screen (back to it when it is the entry before, as in [History entries](history-after-a-save.md#history-entries)), which shows the sign-in form.
- **Back from a recipe:** a card links to `recipes/{id}?from=find`, and the recipe page then shows Back (to Find recipes) to `find` ([Navigation](navigation.md#the-back-button)). The Find page shows its search, filters and results as they were, because `FindSearchState` is one per app, in memory. The start screen's search is kept apart. A sign-out forgets both.
- **Pinning:** a recipe of another member that the member pins on its page (opened from Find too) shows on the start screen, see [Pins and views](pins-and-views.md#pins).

## Files

- `src/RSipe.Lib/Recipes/RecipeScope.cs`
- `src/RSipe.Client/Pages/FindPage.razor`, `RecipeSearchPage.cs` (shared with the start screen), `src/RSipe.Client/Services/RetryLoop.cs`
- `src/RSipe.Client/Components/RecipeCardList.razor`, `RecipeSearchBar.razor`, `RecipeSortMenu.razor`, `RecipeFilterPanel.razor` (its Cook group)
- `src/RSipe.Client/Services/FindSearchState.cs`, `FindSortChoice.cs`
- `tests/RSipe.App.Tests/ListHeaderMarkupTests.cs`
