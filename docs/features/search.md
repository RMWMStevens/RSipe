# Search and filters

The start screen has a search box and a Filters button. Typing two or more letters or digits narrows the [recipe list](recipes.md) to the recipes that hold the words, in the name or in an ingredient. Filters narrow it by whose recipes, type, ready-in time and ingredients that must be in or out, and, for a member with a diet or an avoid rule, by whether a recipe fits their [food rules](food-rules.md). The server does the matching: `GET /api/v1/recipes` takes the search and the filters as query parameters. Nothing is stored on the device: a new start begins with no search.

## What the user sees

```mermaid
block-beta
    columns 3
    search["Search recipes: Name or ingredient (x clears)"]:2 filters["Filters (3)"]
    chips["(Dinner x) (30 min or less x) (With chicken thigh x) Clear all"]:3
    status["2 recipes"]:3
    card1["Kippensoep · Dinner · 30 min · Bas"]:3
    card2["Honey soy chicken · Dinner · 30 min · Cleo"]:3
```

- **Search box:** under the page title. The search runs 300 ms after the last key, so fast typing sends one call. Under two letters or digits (punctuation does not count) it is not a search and the normal list shows. The clear button empties the box and puts the focus back in it.
- **Filters button:** opens the panel and shows how many filters are on, such as "Filters (3)". Each type, each ingredient and each of the other filters counts as one. `aria-expanded` follows the panel.
- **The panel** has five filters, a food rules switch for some members, and two buttons:

```mermaid
block-beta
    columns 1
    whose["Whose recipes: (Everyone) (Mine) (One cook) + a cook list"]
    type["Type, any of these: (Dinner) (Lunch) (Breakfast) (…)"]
    ready["Ready in at most: (Any time) (15 min) (30 min) (45 min) (1 hour)"]
    fits["[x] Fits my food rules (only with a diet or an avoid rule)"]
    with["Must have: Add an ingredient + chips"]
    without["Leave out: Add an ingredient + chips"]
    show["Show 3 recipes"]
    clear["Clear all"]
```

- **Whose recipes:** Everyone; Mine (the member's recipes, drafts too); One cook (that member's published recipes). The cook list holds the members with at least one published recipe, without the member and without members who left. "One cook" shows only when there is a cook, and starts with the first one in the list.
- **Type** is the editor's type picker, with the hint "(any of these)". A recipe matches when it has any of the chosen types.
- **Ready in** keeps the recipes that are ready in at most 15, 30, 45 or 60 minutes. A recipe with no ready-in time drops out as soon as a limit is on.
- **Must have** and **Leave out** are pickers like the editor's ingredient field: they suggest catalogue names in either language that match the typed text, ignoring case and accents (the same name first, then names that start with it, then names that hold it), at most 6 at a time. A pick becomes a removable chip. Each list holds at most 10 ingredients, and an ingredient is never in both lists.
- **Fits my food rules:** a switch under "Ready in", shown only to a member with a diet or an avoid rule. It has help text: a recipe with an ingredient that has no labels yet stays in the list. It counts as one filter, shows as a chip, and is off at each start.
- **Show n recipes** closes the panel and moves the focus to the count. While the panel is open, the results update under it. **Clear all** removes the search and every filter.
- **With the panel closed**, each filter is a chip under the search row. A chip removes its filter, and "Clear all" removes everything.
- **The status line** under the search says "Searching…", "{n} recipes" or "1 recipe", "No recipes match", or "Can't search right now. Try again in a moment.". It is a live region, so a screen reader reads each change. With no recipe left, a button "Clear search and filters" shows the normal list again.
- **Back** from a recipe shows the same search and results. `RecipeSearchState` holds them for the app session. They are forgotten when the session ends (sign-out, leaving RSipe, any 401 while a member was signed in) through `AccountStore.SignedOutAsync` (see [Login](login.md#the-app)), and on a new start.

## How a search is matched

- The text is normalized as in [Recipes](recipes.md#data) (`TextNormalizer`: lower case, no accents, spaces collapsed; an accent typed as a letter plus a combining mark, a zero-width space and a soft hyphen are dropped) and split into words. A word is a run of letters and digits of any script; any other character, an emoji too, ends it. So "kip, curry", "kip,curry", "(Kip) curry!" and "kip-curry" all search for the words `kip` and `curry`, and "100%" for `100`. A text that has no words, such as "%%", is no search and lists every recipe. Each word must be in the recipe's name, or in the Dutch or English name or plural of one of its ingredients, as part of a word: "kip" finds "Kippensoep" and a recipe with "kipfilet". Words may come in any order. Only the first 10 different words count, which keeps the query small: without that limit, a text of 41 one- and two-letter words took 87 ms at most (same method as in [Speed](#speed), 9 Dec 2026).
- A recipe holds a word through the name text `Recipes.NameNormalized` or through an ingredient. The plurals have no normalized column, so the server reads the catalogue once per call and matches the words against the names and plurals in memory.
- The filters and the words all have to match. "Must have" needs every listed ingredient, "Leave out" none of them.
- A search lists the recipes that hold every word in their name first, then the others. Inside each group, newest first, as in the plain list. After the query, the server moves the name matches to the front in memory; it checks the name after normalizing it.
- The list is always the recipes the member may see: published recipes and the member's own drafts. A draft of someone else never matches, whatever the search.

## API

`GET /api/v1/recipes` answers the whole list without parameters (see [Recipes](recipes.md)). All parameters are optional and are combined with AND. The answer is the same list of summaries.

| Parameter | Value | Meaning |
|---|---|---|
| `q` | text, at most 100 characters | The search text. Under two letters or digits (punctuation does not count) it is ignored, and only the first 10 different words count |
| `by` | `mine`, or a member id | The member's own recipes, or that member's published recipes |
| `types` | the type flags as one number | Any of these types. 0 or an unknown flag gives 400 |
| `ready` | minutes, 1 to 10080 (the app sends 15, 30, 45 or 60) | Ready in at most this many minutes |
| `with` | up to 10 ingredient ids, comma separated | The recipe has every one |
| `without` | up to 10 ingredient ids, comma separated | The recipe has none |
| `fits` | `1` (or `0`, which is the same as leaving it out) | The recipe does not break the caller's [food rules](food-rules.md): the list leaves out the recipes with `breaksRules`. Without rules it changes nothing. Any other value gives 400 |

`GET /api/v1/recipes/cooks` lists the members of the cook filter: `[{"id":3,"name":"Bas"}]`, by name. Like every recipe call it needs a signed-in member.

A value that is out of range, too long, too many or malformed answers 400 with ProblemDetails that names the parameter, such as "The search is not valid: ready is not a number of minutes from 1 to 10080." A repeated id in a list counts once. The server does not check that an ingredient is not in both `with` and `without`: such a query matches nothing. The server logs the reason as a warning, like the other 400s (`Recipe list: search rejected, by is not mine or a member id`), never the search text. The search text is not in the app's logs or in OpenObserve: the span shows the query string as `Redacted` ([Logging](logging.md#what-is-never-sent)), and `SearchApiTests` checks that no app log line holds it. Apache's own access log for rsipe.com may hold the query string of each request: its `CustomLog` line on the server is not checked yet.

```mermaid
sequenceDiagram
    actor Member
    participant Page as Recipe list (Blazor)
    participant API as GET /api/v1/recipes
    participant DB as SQLite
    Member->>Page: types "kip"
    Page->>Page: waits 300 ms for the next key
    Page->>API: ?q=kip
    API->>API: RecipeQuery.TryParse
    API->>DB: the catalogue names and plurals
    API->>DB: recipes where name or ingredient holds the word
    API-->>Page: the summaries, name matches first
    Page->>Page: drops the answer when a newer search started
    Page-->>Member: "3 recipes" and the cards
```

## Speed

A search must answer in under 100 ms on 2000 recipes of 15 ingredient lines each. Measured on 8 Dec 2026 on a Release publish on the development PC, with 10 members and 2000 recipes (20 calls per shape, after a warm-up, timed by the caller): the slowest call was 59 ms (the whole list with no parameters, 267 KiB), the slowest of the others 25 ms, and the medians were 4 to 13 ms.

The plans (`EXPLAIN QUERY PLAN`) show what is and is not served by an index:

- The text match scans `Recipes` (`instr` on `NameNormalized`): no ordinary index serves a match inside a word. A recipe's ingredient lines are looked up through `IX_RecipeIngredients_RecipeId`.
- One cook and Mine use `IX_Recipes_AuthorId`. Must have and Leave out look up the lines through `IX_RecipeIngredients_RecipeId`, one lookup per recipe.
- Types and ready-in are plain checks on the scanned rows.
- The cook list reads `Users`, with one lookup through `IX_Recipes_AuthorId` per member.
- Every list call reads the caller's [food rules](food-rules.md) (one small query) and marks each recipe with one `EXISTS` over its lines and their ingredients. Measured on 10 Dec 2026 on the same kind of data (2000 recipes, 10 members, 50 calls, medians): the whole list took 10.4 to 11.9 ms on `main`, 12.3 to 13.3 ms for a member without rules and 18.2 to 20.2 ms for a member with rules (slowest call 72.8 ms); `fits=1` took 14 ms (294 recipes back).

When a library of tens of thousands of recipes makes the scan slow, the next step is a full-text index (FTS5).

## Fast start

The start screen follows [Fast start](../fast-start.md). The search row is plain markup in the first render, and nothing is read or sent before it: no HTTP, no JSON, no `IJSRuntime`. The cooks, the catalogue and the food rules load when the panel opens, not before. A search runs after the first render, only when the member typed one.

## Failure

A failed search keeps the typed text and the filters, shows no recipe cards and shows the failure in the status line. When the [retry banner](retry-banner.md)'s health check reaches the API again (it runs at the start and when the app comes back to the foreground), the page runs the search again; otherwise a change of the query does. A 401 on the search, the cooks or the catalogue ends the session as on every recipe call, see [Login](login.md#the-app). When the cooks or the catalogue can't be loaded, the panel says so, shows what did load, and tells the member to close and open Filters to try again: the panel loads its lists each time it opens. When the food rules can't be loaded, the "Fits my food rules" switch is not shown, without a message.

## Files

- `src/RSipe.Lib/Recipes/RecipeQuery.cs`, `Cook.cs`, `IngredientMatch.cs`, `RecipePaths.cs` and `src/RSipe.Lib/RSipeJsonContext.cs`
- `src/RSipe.App/Recipes/RecipeEndpoints.cs`, `RecipeOrchestrator.cs`
- `src/RSipe.Client/Pages/RecipeList.razor`, `src/RSipe.Client/Components/RecipeSearchBar.razor`, `RecipeFilterPanel.razor`, `IngredientFilterPicker.razor`, `TypePicker.razor`, `IngredientForm.razor`
- `src/RSipe.Client/Services/RecipeSearchState.cs`, `RecipeApi.cs`, `AccountStore.cs` (it calls `RecipeSearchState.Forget`)
- `src/RSipe.Client/wwwroot/css/app.css`, `src/RSipe.Client/Resources/Strings.resx`, `Strings.nl.resx`
- `tests/RSipe.Lib.Tests/Recipes/RecipeQueryTests.cs`, `IngredientMatchTests.cs`, `tests/RSipe.App.Tests/SearchApiTests.cs`, `SessionEndTests.cs`
