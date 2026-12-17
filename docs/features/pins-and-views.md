# Pins and views

A member sorts the start screen's recipe list in nine ways (the [Find page](find.md) has the same nine, with its own pick), pins recipes to a "Pinned" row above it, and narrows it to their own recipes or other people's with the chips "All · Mine · Others". A member can also add someone else's recipe to their own recipes ([Added recipes](#added-recipes)). The sort uses how often and how lately recipes are opened, so RSipe counts a view each time a member opens a recipe, once a day.

## What the user sees

```mermaid
block-beta
    columns 4
    title["Recipes"] filters["(filters icon)"] search["(search icon)"] new["+ New"]
    owner["(check) All · Mine · Others"]:4
    pinnedtitle["Pinned"]:4
    pin1["Thaise curry (clock) 35 min"]:2 pin2["Overnight oats (clock) 10 min"]:2
    count["12 recipes"]:3 sort["(sort icon) Newest"]
    card1["Chicken satay with rice · (clock) 40 min · Dinner"]:4
    menu["Sort by: Suggested · Recent · Newest · Oldest · Popular · A to Z · Z to A · Time (up) · Time (down)"]:4
```

- **Sort button:** a pill under the title line, at the right edge of the list's count line. It shows an icon, the current order and, for the two time orders, an arrow. Its accessible name is "Sort: Newest". A tap opens a menu of nine radio options (the `.popup-menu` and `.choice-option` rules of `css/menus-and-settings.css`; the [Settings page](settings.md) rows share the `.choice-option` rules). Arrow keys move through the options, Enter, Escape or a tap closes it, and the focus goes back to the button. While the menu is open it has its own history entry at the same address (`PopupHistory`, the way [cooking mode's All steps](cooking-mode.md) works), so the phone's Back button closes the menu and stays on the page. Any other close takes the entry off again with `history.back()`, so a closed menu leaves no extra entry. Opening runs no script call. The open, close, focus and Back code is shared with the [More menu](recipe-page.md#the-more-menu) and the filters popover in `Components/PopupMenuBase.cs`; `RecipeSortMenu.razor` keeps the arrow-key and Enter rules.
- **Sorting** (below) is on the device, and the pick is kept across visits.
- **Whose recipes:** three chips "All · Mine · Others" under the title line, above the Pinned row (Dutch: "Alles · Van mij · Van anderen"). They are radio buttons drawn as chips, with the `.choice` look of the Find page's "Everyone / One cook" (`css/search-and-recipe-page.css`; the group has a hidden legend "Whose recipes"). The picked chip has a check mark, bold text and a thicker edge, so it does not rely on colour. "Mine" keeps the member's own recipes (drafts too: `IsMine`); "Others" keeps the rest of the start screen's list: the recipes of other members that the member pinned or added, and the published ones of their groupmates. All is the default. The pick is on the device (`RecipeOwnerChoice`, `localStorage` key `rsipe.owner`, the name of the pick, an unknown or missing value means All), like the sort. `RecipeOwnerFilter` (in the Lib) narrows the list on the device, so a pick makes no call and works offline. It also applies to search results, and the status line and the count count the narrowed list. An empty result says "No recipes here for this choice." The chips show only while the start screen's list holds a recipe of someone else (`RecipeOwnerFilter.HasOthers`), also during a search; a member with only their own recipes sees no chips, and the list is "All". A kept Mine or Others pick counts as All while the chips are gone (`RecipeOwnerFilter.Effective`), so it never hides the list. It is not deleted: the chips come back with the pick when a recipe of someone else is in the list again ([record 14](../decisions/20261213-pins-and-sorting.md#14-when-do-the-all-mine-and-others-chips-show)).
- **The count** ("12 recipes") counts the recipes under the Pinned row. During a search or filter there is no count line: the status line says how many recipes match (it is a live region) and holds the sort button at its end, on the same line ([Search](search.md#what-the-user-sees)).
- **Pinned row:** small cards that scroll sideways, the latest pin first. A card has the photo (or a plain tile), the name, a "Draft" badge for a draft, the ready-in time and, for a recipe of another member, the author's name. It shows nothing when no recipe is pinned, while a search or filter is on, and with "Mine" or "Others" picked: then the pinned recipes that match are in the list below, among the rest. A pinned recipe is not listed a second time below. A recipe of another member that the member pinned stays on the start screen, in this row, even though the rest of the list holds only the member's own recipes, the ones they added and those of their groupmates.
- **Pin row:** on the recipe page, the last row of the [More menu](recipe-page.md#the-more-menu). It says "Pin" with an empty pin, or "Unpin" with a filled pin while the recipe is pinned; it has no `aria-pressed`, because its word says what a tap does. While the recipe is pinned, a small filled pin in the accent colour (6.6 / 5.4 on `--bg`, see [Theme](theme.md)) follows the name in the heading, with the accessible text "Pinned"; it is not printed. The mark shows and goes at once on a pin or unpin. A failed pin or unpin puts the state back, the mark too, and shows "Can't pin or unpin right now. Try again in a moment." A 401 puts the state back and ends the session ([Accounts](accounts.md#the-app)): the page then shows what it shows for a 401 on load, "You are signed out" or the sign-in form, and no recipe.
- **Card line:** each card's second line starts with a clock and the ready-in time, then the types, then the author, only on another member's recipe (on every card of one, on the start screen and on the Find page). A draft card has its "Draft" badge as well (a draft is always the member's own, so it has no author), and the page of a draft says "Only you see this draft. Publish shows it to everyone."

## Sorting

| Option | Order |
|---|---|
| Suggested | Only what fits everyone eating, the fewest dislikes first, then newest ([Who's eating](whos-eating.md#suggested)). |
| Recent | The member's last opening first. A recipe the member did not open in the last 12 months comes last (once the sweep has run). |
| Newest (the default) | Newest first: by publish time, and by creation time for a draft. |
| Oldest | The reverse of Newest. |
| Popular | Most views in the last 12 months first ([Views](#views)). |
| A to Z, Z to A | By name, with accents and capitals ignored (`TextNormalizer`). |
| Time, shortest first and longest first | By the ready-in time. A recipe without one comes last in both. |

- A tie falls back to newest first (the later `Id` first). Oldest uses the earlier `Id` first.
- With search words, the recipes that hold every word in their name come first, then the sort applies inside each group, see [Search and filters](search.md#how-a-search-is-matched).
- The server answers newest first, with the data the sort needs. `RecipeSorter` (in the Lib) orders on the device, so a pick needs no call ("Suggested" also loads the food rules, to say when they fail). The pick is in `localStorage` under `rsipe.sort`, as the option's name, and an unknown or missing value means Newest. The Find page keeps its own pick under `rsipe.find-sort` (`FindSortChoice`), and an unknown or missing value there means Popular. Signing out keeps both: they hold no personal data.
- The list copy on the device (`RecipeListText`, version `v6`: the start screen's recipes, the member's own, the pinned and added ones and those of their groupmates) holds each recipe's listed time, views, last opening and pin time, so the first render sorts without HTTP or JSON, see [Fast start](../fast-start.md).

## Views

A view is one opening of a recipe page by a member. The page sends `POST /api/v1/recipes/{id}/views` once per visit, after it loaded the recipe.

- A member counts once per recipe and day (UTC). A second opening on the same day only moves that member's last opening to the later time. The next day counts again.
- A member's own openings count, and so do openings of their own recipes and drafts.
- "Popular" sorts on the number of members and days, in the last 12 months, that opened the recipe, so it drops a little when a member who opened it leaves.
- The recipe call (`GET /api/v1/recipes/{id}`) counts nothing, so a cooking screen, a reload by the app and the like do not add views.
- A view of a recipe the member cannot see (someone else's draft) is refused with 404 and stores nothing.

### How long views are kept

A member's day rows are kept for 12 months, so RSipe holds no old record of what a member opened (the retention rule: [Roel's decision](../decisions/20261213-pins-and-sorting.md#9-how-long-are-the-recipe-views-kept)).

```mermaid
flowchart LR
    Open["A member opens a recipe"] --> Row["RecipeViews row: member, recipe, day"]
    Row -->|"day inside the last 12 months"| Popular["Popular and Recent read the row"]
    Row -->|"day older than 12 months"| Sweep["Daily sweep: adds the rows to Recipes.OlderViews, deletes them"]
    Sweep --> Total["A number per recipe: no member, no day"]
```

- **The cutoff** is today (UTC) 12 months back (`ViewRetention.Cutoff`): a row of that day still counts, an older one does not. The sweep and "Popular" use the same value, so "Popular" counts only the window also between two sweeps.
- **The sweep** (`RecipeViewSweepService`) runs 5 minutes after the app starts, then every day, built like the [photo sweep](photos.md) (a `BackgroundService` on a timer, so the start does no database work). One run takes one cutoff and does two statements in one transaction: it adds each recipe's old rows to its `OlderViews`, then deletes the rows older than the cutoff. A crash between them rolls both back, so no view is lost or counted twice. A second run on the same day finds no old row and changes nothing. A failed run is logged ("View sweep failed", with no personal data) and the next day's run tries again.
- **The total** (`Recipes.OlderViews`) is one number per recipe. It is not shown anywhere and does not change the recipe's `Version` or `ContentStamp`. A recipe's delete removes it with the recipe; a member's leaving deletes that member's rows and leaves the total, which holds no member.
- "Recent" reads the member's rows, so it forgets an opening once the sweep deletes its row.
- The [nightly database copies](backups.md) keep a row that the sweep deleted for up to 30 days.

## Pins

A pin belongs to one member and one recipe. Pinning a recipe twice changes nothing and keeps the first pin time. Other members never see a member's pins: the list holds only the caller's pin time. A member can pin a published recipe or their own draft. Unpinning removes only the caller's own pin, and answers 204 also when there was none.

A pin of another member's recipe keeps it on the start screen: `GET /api/v1/recipes?by=home` returns the caller's own recipes, every recipe they pinned or added and the published recipes of their [group](groups.md#the-lists) members. The recipe page keeps the list copy on the device in step (`KeepListInStep` in `RecipePage.Actions.cs`): a pin of another member's recipe adds it with `RecipeListStore.AddIfMissing`, so it shows on the start screen at once. An unpin only clears the pin time: the recipe of a groupmate, or one the member added, stays on the start screen, and the fresh list that follows when the start screen opens drops any other.

## Added recipes

A member can add someone else's recipe to their own recipes. It then shows in the start screen's list, with its cook's name, and not in the Pinned row unless it is pinned too. Pin and add are separate: a pinned recipe keeps its Pinned row, and an add keeps the recipe in the list also when the group that showed it ends. An add belongs to one member and one recipe, like a pin: adding twice changes nothing and keeps the first time (`AddedAt`), and removing answers 204 also when there was none.

```mermaid
flowchart LR
    Put["PUT recipes/{id}/add"] --> Seen{"The caller may see the recipe?"}
    Seen -->|"no"| NotFound["404"]
    Seen -->|"yes"| Own{"The caller wrote it?"}
    Own -->|"yes"| Refused["403"]
    Own -->|"no"| Row["RecipeAdds row: recipe, member, time"]
    Row --> Home["by=home lists the recipe"]
```

- **Who can add:** a published recipe of another member. A recipe of the caller's own is refused (403): it is on their list already. A recipe the caller may not see (someone else's draft, or none) gives 404.
- **On the start screen:** `RecipeOrchestrator.Filter` adds "the caller added it" to the `by=home` rule. The summary does not say it was added: the card shows the cook's name as on any recipe of someone else.
- **Remove:** an add that is removed leaves the list at the next fresh list, unless the member pinned the recipe or it is a groupmate's.
- **The row:** the third row of the recipe page's [plus menu](recipe-page.md#the-plus-menu), on a published recipe of another member, never on the member's own. It says "Add to my recipes" with an empty bookmark, or "Remove from my recipes" with a filled one while the recipe is added (Dutch: "Zet bij mijn recepten", "Haal uit mijn recepten"). The state comes from `isAdded` in the recipe call and changes at once on a tap. A failed call puts it back and shows "Can't change your recipes right now. Try again in a moment."; a 401 acts as for a pin.
- **On the device:** `AddedRecipes.SetAsync` makes the call. An add puts the recipe on the device's list (`AddIfMissing`, while a list is known) and starts the sync of the offline copies: it shows on the start screen at once, also offline. An add or a removal also sets `IsAdded` in the recipe's kept copy. A removal leaves the list as it is.

## Data

| Table | Columns | Rules |
|---|---|---|
| `RecipeViews` | `Id`, `RecipeId`, `UserId`, `Day` (a date), `LastOpenedAt` | One row per recipe, member and day (unique index on the three). Deleted with the recipe or the member, and by the sweep once its day is older than 12 months. |
| `Recipes.OlderViews` | an `int`, `NOT NULL DEFAULT 0` | The views of days that left the window, summed by the sweep. No member, no day. |
| `RecipePins` | `Id`, `RecipeId`, `UserId`, `PinnedAt` | One row per recipe and member (unique index). Deleted with the recipe or the member. |
| `RecipeAdds` | `Id`, `RecipeId`, `UserId`, `AddedAt` | One row per recipe and member (unique index, the recipe first). Deleted with the recipe or the member. |

The migration `AddRecipeViewsAndPins` only adds the two tables, `AddRecipeAdds` only adds the one table, and `AddRecipeOlderViews` only adds the one column, so the release before each still runs on the new schema. An account's removal deletes that member's views, pins and adds by hand, because the user row stays (see [Accounts](accounts.md#leaving)).

## API

All calls need a signed-in member (401 without one).

| Call | Answer |
|---|---|
| `POST /api/v1/recipes/{id}/views` | Counts a view for the caller: 204, or 404 when the recipe is not visible to the caller. |
| `PUT /api/v1/recipes/{id}/pin` | Pins the recipe for the caller: 204, or 404 when it is not visible. |
| `DELETE /api/v1/recipes/{id}/pin` | Unpins it: 204. |
| `PUT /api/v1/recipes/{id}/add` | Adds someone else's recipe to the caller's own recipes: 204, 404 when it is not visible, 403 for the caller's own recipe. |
| `DELETE /api/v1/recipes/{id}/add` | Removes the add: 204, also when there was none. |
| `GET /api/v1/recipes` | Each summary also has `listedAt`, `views`, `lastOpenedAt` (the caller's), `pinnedAt` (the caller's) and `version` (the recipe's, for the [offline copies](offline-recipes.md)). `by=home` lists the caller's own recipes, the ones they pinned or added and those of their group members, see [Search and filters](search.md#api). |
| `GET /api/v1/recipes/{id}` | The recipe also has `isPinned`, and `isAdded` (true for a recipe of another member that the caller added; false for the caller's own). |

## Failure

- A view that cannot be sent is lost: the page does not retry it. The list on the device gets the new last opening at once, so "Recent" is right until the next list answer.
- A failed view sweep is logged and the next day's run tries again; until then "Popular" is right anyway, because it counts only the window.
- A pin or an unpin that fails (offline, a server error) puts the state back and says so. A pin made on the recipe page adds the recipe to the list copy on the device at once, and an unpin clears its pin time there. A pin also starts the sync of the [offline copies](offline-recipes.md#the-sync), so the pinned recipe gets its copy. A copy shown with no connection takes its pin state from that list.

## Speed

The list call also counts the views of each recipe and looks up the caller's last opening and pin, with three subqueries per recipe on the indexes of the two new tables. Measured on 13 Dec 2026 on a Release publish on the development PC, with the kit of the [search feature](search-speed.md) (2000 recipes of 15 lines, 10 members, no views or pins yet, 20 calls after a warm-up, medians of each run, builds alternated): the whole list took 12.3 to 12.8 ms without the views and pins (3 runs) and 16.1 to 20.0 ms with them (4 runs), and its answer grew from 336 to 483 KiB (about 80 bytes more per recipe). The first render reads the list copy and draws at most 10 cards in all, the Pinned row's cards first. The sort runs on the device on each render, with no cache. Its time on a phone for a large list is not measured. The view count also compares each row's day with the cutoff of the [12-month window](#how-long-views-are-kept): it reads the same index entries as before with one more comparison. Its time is not measured.

## Files

- `src/RSipe.Lib/Recipes/RecipeSortBy.cs`, `RecipeSorter.cs`, `RecipeOwner.cs`, `RecipeOwnerFilter.cs`, `RecipeSummary.cs`, `RecipeListText.cs`, `RecipeScope.cs`, `RecipePaths.cs`, `RecipeDetails.cs`
- `src/RSipe.DAL/Entities/RecipeView.cs`, `RecipePin.cs`, `RecipeAdd.cs`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Migrations/20261213173655_AddRecipeViewsAndPins.cs`, `20261217183755_AddRecipeAdds.cs`, `src/RSipe.DAL/Entities/Recipe.cs` (`OlderViews`), `src/RSipe.DAL/Migrations/20261215115146_AddRecipeOlderViews.cs`
- `src/RSipe.App/Recipes/RecipeActivityOrchestrator.cs`, `ViewRetention.cs`, `RecipeViewSweepService.cs`, `RecipeEndpoints.cs`, `RecipeOrchestrator.cs` (with `RecipeOrchestrator.List.cs`, `.Lines.cs` and `.Save.cs`), `src/RSipe.App/Login/AccountOrchestrator.cs`, `src/RSipe.App/Program.cs`
- `src/RSipe.Client/Pages/RecipeList.razor`, `RecipePage.razor` and `RecipePage.Actions.cs` (the pin, `ToggleAddedAsync`), `src/RSipe.Client/Components/RecipeTopRow.razor` (the More menu's place), `RecipeAddMenu.razor` (the add row), `ChoiceChips.razor` (the chip of the chips row, shared with the filters, the diet field and the default group), `src/RSipe.Client/Components/RecipeSortMenu.razor`, `RecipeMoreMenu.razor`, `PopupMenuBase.cs`
- `src/RSipe.Client/Services/RecipeSortChoice.cs`, `FindSortChoice.cs`, `RecipeOwnerChoice.cs`, `RecipeListStore.cs`, `RecipeApi.cs`, `AddedRecipes.cs`, `RecipeCopies.cs`
- `src/RSipe.Client/wwwroot/css/menus-and-settings.css`, `src/RSipe.Client/wwwroot/css/share-dialog-and-recipe-list.css` (the pinned row and the cards), `src/RSipe.Client/Resources/Strings.resx`, `Strings.nl.resx`
- `tests/RSipe.Lib.Tests/Recipes/RecipeSorterTests.cs`, `RecipeOwnerFilterTests.cs`, `RecipeListTextTests.cs`, `tests/RSipe.App.Tests/RecipeActivityApiTests.cs`, `RecipeAddApiTests.cs`, `RecipeAddMigrationTests.cs`, `RecipeActivityMigrationTests.cs`, `RecipeActivityOrchestratorTests.cs`, `RecipeViewSweepTests.cs`, `RecipeOlderViewsMigrationTests.cs`, `RecipeSortChoiceTests.cs`, `RecipeListStoreTests.cs`, `AddedRecipesTests.cs`
