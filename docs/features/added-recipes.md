# Added recipes

A member can add someone else's recipe to their own recipes. It then shows in the start screen's list, with its cook's name, and not in the Pinned row unless it is pinned too. Pin and add are separate: a pinned recipe keeps its Pinned row, and an add keeps the recipe in the list also when the group that showed it ends. An add belongs to one member and one recipe, like a [pin](pins-and-views.md#pins): adding twice changes nothing and keeps the first time (`AddedAt`), and removing answers 204 also when there was none.

```mermaid
flowchart LR
    Put["PUT recipes/{id}/add"] --> Seen{"The caller may see the recipe?"}
    Seen -->|"no"| NotFound["404"]
    Seen -->|"yes"| Own{"The caller wrote it?"}
    Own -->|"yes"| Refused["403"]
    Own -->|"no"| Row["RecipeAdds row: recipe, member, time"]
    Row --> Home["by=home lists the recipe"]
```

## On the server

- **Who can add:** a published recipe of another member. A recipe of the caller's own is refused (403): it is on their list already. A recipe the caller may not see (someone else's draft, or none) gives 404.
- **On the start screen:** `RecipeOrchestrator.Filter` adds "the caller added it" to the `by=home` rule. The summary does not say it was added: the card shows the cook's name as on any recipe of someone else.
- **Remove:** an add that is removed leaves the list at the next fresh list, unless the member pinned the recipe or it is a groupmate's.
- **The recipe call:** `GET /api/v1/recipes/{id}` has `isAdded`: true for a recipe of another member that the caller added, false for the caller's own. The calls, the `RecipeAdds` table and its migration are in [Pins and views](pins-and-views.md#data).

## In the app

- **The row:** on a published recipe of another member, never on the member's own. On a phone it is a row of the [plus menu](recipe-page.md#the-plus-menu); a wide screen shows it as a [direct action button](recipe-page.md#direct-actions-on-a-wide-screen). It says "Add to my recipes" with an empty bookmark, or "Remove from my recipes" with a filled one while the recipe is added (Dutch: "Zet bij mijn recepten", "Haal uit mijn recepten"). The state comes from `isAdded` in the recipe call and changes at once on a tap. A failed call puts it back and shows "Can't change your recipes right now. Try again in a moment."; a 401 acts as for a pin.
- **On the device:** `AddedRecipes.SetAsync` makes the call. An add puts the recipe on the device's list (`RecipeListStore.AddIfMissing`, while a list is known) and starts the sync of the [offline copies](offline-recipes.md): it shows on the start screen at once, also offline. An add or a removal also sets `IsAdded` in the recipe's kept copy (`RecipeCopies.KeepAddedAsync`). A removal leaves the list as it is.
- **The page's state:** `RecipePage` keeps the add state from the recipe as the API sent it (`_source`), not from its translated copies. A recipe shown from memory or from a copy takes the add state and the pin state of the server's answer once that arrives. A tap on the add row or on the pin that runs, or that started or ended while the recipe loaded, keeps its tapped state (each has its own count of taps and remembers the recipe it was on: a load of another recipe, opened from the timers bar, takes the server's state of that one).

## Files

- `src/RSipe.App/Recipes/RecipeActivityOrchestrator.cs` (`AddAsync`, `RemoveAddAsync`), `RecipeEndpoints.cs`, `RecipeOrchestrator.cs` (`IsAdded` in the read call), `src/RSipe.Lib/Recipes/RecipeDetails.cs`, `RecipePaths.cs`
- `src/RSipe.Client/Services/AddedRecipes.cs`, `RecipeApi.cs`, `RecipeCopies.cs`, `RecipeCopyStore.cs` (`Format`), `RecipeListStore.cs`
- `src/RSipe.Client/Components/RecipeAddMenu.razor`, `RecipeTopRow.razor`, `src/RSipe.Client/Pages/RecipePage.razor`, `RecipePage.Actions.cs` (`ToggleAddedAsync`), `RecipePage.State.cs`, `src/RSipe.Client/Resources/Strings.resx`, `Strings.nl.resx`
- `tests/RSipe.App.Tests/RecipeAddApiTests.cs`, `AddedRecipesTests.cs`, `RecipeApiMemoryTests.cs`
