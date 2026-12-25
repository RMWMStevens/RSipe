# Search on the device

While the server has not answered a [search](search.md), and when it can't, the start screen shows the recipes of the list kept on the device that match. The rest of the search is in [Search and filters](search.md).

`RecipeLocalSearch` (`RSipe.Lib`) matches a search against the list kept on the device (`RecipeListStore.Recipes`, the start screen's list as the last `GET /api/v1/recipes?by=home` answered it, see [Recipes](recipes.md#the-start-screen-and-fast-start)). The Find page keeps no list on the device. A summary (`RecipeSummary`) holds the name, the types, the seasons, the ready-in time, the style, the spice level, the source, the rating average, the draft flag and the mine flag, but no ingredients and no author id, so the device matches names only, with the server's own name rule (`RecipeQuery.Words` and `RecipeSorter.NameHolds`, which also checks the translated name the list carries). The page orders the matches in the member's sort order, name matches first as for a server answer.

```mermaid
sequenceDiagram
    actor Member
    participant Page as Recipe list (Blazor)
    participant Local as RecipeLocalSearch
    participant API as GET /api/v1/recipes
    Member->>Page: types "kip"
    Page->>Local: NameMatches(list on the device, query)
    Local-->>Page: recipes whose name holds "kip"
    Page-->>Member: cards at once, title "Recipes (…)"
    Note over Member,Page: recipes that only this device has show above these cards
    Page->>API: ?q=kip (after the 300 ms pause)
    alt the server answers
        API-->>Page: the summaries
        Page-->>Member: cards of the list are exactly the server's, counted in the title
    else the call fails (no network, server down)
        Page->>Local: Offline(list on the device, query)
        Local-->>Page: name matches narrowed by Type, Season, Ready in, Spice, Style, Rating, Source and Status
        Page-->>Member: those cards, "Searching names only"
        Note over Page,API: the health check reaches the API again, or the retry wait is over: the search runs again
    end
```

- **Before the answer:** the recipes of the list show only for a search text with no filter on (at least two letters or digits); the [recipes that only this device has](#recipes-that-only-this-device-has) are matched apart. The cards show on each key, without the 300 ms pause, and the title shows "(…)", so it never shows a count that is about to change. The status text for a screen reader says "Searching…". The matches come from the page's render, from the list already read: no HTTP, JSON or script call. A search kept from before (Back from a recipe) that the server has not answered yet shows them in the first render. With a filter on, the recipes of the list wait for the server: none of their cards shows and then goes. With no list on the device, no card of the list shows.
- **The server's answer replaces them:** the cards of the list are then exactly the server's results in the member's order, with the [recipes that only this device has](#recipes-that-only-this-device-has) above them. An ingredient-only match shows under the name matches, and a recipe on the device that the server no longer has goes away. An older answer is still dropped (`RecipeSearchState.Request`). The device's matches are not kept in `RecipeSearchState.Results`, which stays "what the server answered", so the filters sheet's "Show n recipes" is right.
- **When the search fails** (any answer other than OK or signed out): the cards are the recipes of the list on the device that hold every search word in their name (all of them when only filters are on), narrowed by the filters a summary can check:

| Filter | On the device |
|---|---|
| Type | any of the picked types |
| Season | any of the picked seasons |
| Ready in | the shortest and the longest time; a recipe without a time drops out when a limit is on, as on the server |
| Spice at most | the picked level or lower; a recipe without a level drops out |
| Easy or fancy | the picked style; a recipe without a style drops out |
| Rating | the average the summary carries is at least the picked stars; a recipe without ratings drops out |
| Source | one of the picked sources |
| Status | only drafts, or only published recipes |
| Must have, Leave out, [Diet, Without allergens](diet-and-allergen-filters.md), Fits my food rules, [Last cooked](more-filters.md#last-cooked) | not applied: a summary has no ingredients, and neither the food rule flag nor the cooked rows are kept on the device |

  The status text says "Searching names only", and adds "Some filters are off." when one of the filters that are not applied is on. With no match, or no list on the device, it says "Can't search right now. Try again in a moment." and no cards show. When the [connection state](connection.md)'s health check reaches the API (`OnApiChanged`; at the start, when the app comes back to the foreground, and after the app was offline), after 2, 5, 15 and 30 seconds, then every 60 while the API is reachable (`RetryLoop`, started by `RecipeSearchPage.RetrySearchLater`), or the query changes, the search runs again and the server's answer replaces the device's cards.
- **What the matches cover:** the device's list is the start screen's, so only the server finds the others.

## Recipes that only this device has

A new recipe that is [not sent yet](offline-drafts.md), and a save for a recipe the server no longer has, are never in a server answer. So during a search or a filter the device matches them itself (`RecipeLocalSearch.OnDeviceOnly`), with the rules of the table above, also after the server answered:

- The matches show under the search field, above the results, and count in the title, in "{n} recipes" and in "Show n recipes". With only such a match, the page does not say "No recipes match".
- With Must have, Leave out, Diet, Without allergens, Fits my food rules or Last cooked on, they are left out, because the device can't check these filters. After a failed search they show, under "Searching names only. Some filters are off."
- "Others" leaves them out, as they are the member's own.
- The filters sheet reads them too: the Status group, the Season group and the ends of the Ready in slider.

## Files

- `src/RSipe.Lib/Recipes/RecipeLocalSearch.cs`, `RecipeQuery.cs`, `RecipeSorter.cs`
- `src/RSipe.Client/Pages/RecipeSearchPage.cs` (`DeviceMatches`, `OnApiChanged`), `RecipeList.razor`
- `src/RSipe.Client/Services/RecipeSearchState.cs`, `DeviceView.cs`
- `tests/RSipe.Lib.Tests/Recipes/RecipeLocalSearchTests.cs`, `tests/RSipe.App.Tests/ListHeaderMarkupTests.cs`
