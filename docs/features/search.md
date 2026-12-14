# Search and filters

The start screen has a search button and a Filters button on the title line. The search button opens the search box, and the Filters button opens the panel. Typing two or more letters or digits narrows the [recipe list](recipes.md) to the recipes that hold the words, in the name or in an ingredient. Filters narrow it by whose recipes, type, ready-in time and ingredients that must be in or out, and, for a member with a diet or an avoid rule, by whether a recipe fits their [food rules](food-rules.md). The server does the matching: `GET /api/v1/recipes` takes the search and the filters as query parameters. While the server has not answered, and when it can't, the start screen shows the recipes of the [list kept on the device](#on-the-device) that match by name. The search itself is not stored: a new start begins with no search.

## What the user sees

```mermaid
block-beta
    columns 4
    title["Recipes"] search["(search icon)"] filters["(filters icon, badge 3)"] new["+ New"]
    box["Search recipes: Name or ingredient (x clears)"]:4
    chips["(Dinner x) (Up to 30 min x) (With chicken thigh x) Clear all"]:4
    status["2 recipes"]:3 sort["(sort icon) Newest"]
    card1["Kippensoep · (clock) 30 min · Dinner · Bas"]:4
    card2["Honey soy chicken · (clock) 30 min · Dinner · Cleo"]:4
```

- **Title line** (the page's top row, see [Navigation](navigation.md)): the title, a round search button, a round Filters button and the "New" button, on one line at 360 px in English and in Dutch. At 320 px the buttons may wrap under the title. The buttons have an icon and no text. "New" is the visible text of the button that makes a recipe, and its accessible name stays "New recipe". The search and Filters buttons show once the list has a recipe, or while a search is on.
- **Search box:** closed at each start. The search button opens it on its own line under the title line and puts the focus in it (`aria-expanded` and `aria-controls` on the button follow it). Pressing the button again, or Escape in an empty box, closes it and puts the focus back on the button. Closing it empties the text, so the normal list shows again. A kept search text keeps the box open. The search runs 300 ms after the last key, so fast typing sends one call. Under two letters or digits (punctuation does not count) it is not a search and the normal list shows. The clear button empties the box and puts the focus back in it.
- **Filters button:** opens the panel. With filters on it has a badge with their number and the accessible name "Filters, 3 on". Each type, each ingredient, the ready-in range and each of the other filters counts as one. `aria-expanded` follows the panel, also when "Show n recipes" closes it.
- **Motion:** the search field and the panel drop in 8 px with a fade (150 ms) when they open, and go at once when they close. See [Motion](motion.md).
- **The panel** has five filters, a food rules switch for some members, and two buttons:

```mermaid
block-beta
    columns 1
    whose["Whose recipes: (Everyone) (Mine) (One cook) + a cook list"]
    type["Type, any of these: (Dinner) (Lunch) … as many as fit on one line, then (…)"]
    ready["Ready in: two-handle slider from the shortest to the longest time of the recipes, shows 'Any time'"]
    fits["[x] Fits my food rules (only with a diet or an avoid rule)"]
    with["Must have: Add an ingredient + chips"]
    without["Leave out: Add an ingredient + chips"]
    show["Show 3 recipes"]
    clear["Clear all"]
```

- **Whose recipes:** Everyone; Mine (the member's recipes, drafts too); One cook (that member's published recipes). The cook list holds the members with at least one published recipe, without the member and without members who left. "One cook" shows only when there is a cook, and starts with the first one in the list.
- **Type** is the editor's type picker, with the hint "(any of these)". A recipe matches when it has any of the chosen types. The first line holds as many types as fit, most common first, and a "…" button shows the rest on a second line (see [Recipes](recipes.md#the-editor) for how the width is measured). A chip keeps room for its check mark, so pressing a type never moves another one.
- **Ready in** is a slider with two handles, a shortest and a longest time, and the range as text next to the label: "Any time", "Up to 45 min", "At least 20 min", "20 min to 1 h 15 min" or "Exactly 45 min". The steps grow: 5 minutes up to 1 hour, 15 minutes up to 2 hours, 30 minutes up to 4 hours, hours up to a day, then days up to 7 (`ReadySteps`, `RSipe.Lib`, 46 steps). The slider's two ends come from the recipes on the device: the shortest and the longest ready-in time of the whole list, rounded out to a step. A handle at its end means no limit on that side. The handles cannot cross: a handle stops at the other one. With both limits on, the range then reads "Exactly …". Each handle is a native range input, so the arrow keys, Home and End move it. A limit that is on stays on the slider when the list changes. The slider shows only when at least two different times exist, or a limit is on. A recipe with no ready-in time drops out as soon as a limit is on.
- **Must have** and **Leave out** are pickers like the editor's ingredient field: they suggest catalogue names in either language that match the typed text, ignoring case and accents (the same name first, then names that start with it, then names that hold it), at most 6 at a time. A pick becomes a removable chip. Each list holds at most 10 ingredients, and an ingredient is never in both lists.
- **Fits my food rules:** a switch under "Ready in", shown only to a member with a diet or an avoid rule. It has help text: a recipe with an ingredient that has no labels yet stays in the list. It counts as one filter, shows as a chip, and is off at each start.
- **Show n recipes** closes the panel and moves the focus to the count. While the panel is open, the results update under it. **Clear all** removes the search and every filter.
- **With the panel closed**, each filter is a chip under the title line (and the search box, when it is open). A chip removes its filter, and "Clear all" removes everything; the ready-in range is one chip ("Up to 30 min") that removes both handles' limits. After "Clear all" the focus goes to the Filters button, because the chips are gone. After "Clear search and filters" (the no-match button) it goes to the search box when it is open, else to the Filters button.
- **The status line** under the search says "Searching…", "{n} recipes" or "1 recipe", "No recipes match", "Searching names only" ("Alleen op naam zoeken"), "Searching names only. Some filters are off." ("Alleen op naam zoeken. Sommige filters staan uit."), or "Can't search right now. Try again in a moment.". The "names only" lines are for a failed search that shows [the device's recipes](#on-the-device). It is a live region, so a screen reader reads each change. With no recipe left, a button "Clear search and filters" shows the normal list again.
- **Back** from a recipe shows the same search and results, with the search box open when it was. `RecipeSearchState` holds them (and whether the box is open) for the app session. They are forgotten when the session ends (sign-out, leaving RSipe, any 401 while a member was signed in) through `AccountStore.SignedOutAsync` (see [Login](login.md#the-app)), and on a new start.

## How a search is matched

- The text is normalized as in [Recipes](recipes.md#data) (`TextNormalizer`: lower case, no accents, spaces collapsed; an accent typed as a letter plus a combining mark, a zero-width space and a soft hyphen are dropped) and split into words. A word is a run of letters and digits of any script; any other character, an emoji too, ends it. So "kip, curry", "kip,curry", "(Kip) curry!" and "kip-curry" all search for the words `kip` and `curry`, and "100%" for `100`. A text that has no words, such as "%%", is no search and lists every recipe. Each word must be in the recipe's name, or in the Dutch or English name or plural of one of its ingredients, as part of a word: "kip" finds "Kippensoep" and a recipe with "kipfilet". Words may come in any order. Only the first 10 different words count, which keeps the query small: without that limit, a text of 41 one- and two-letter words took 87 ms at most (same method as in [Speed](#speed), 9 Dec 2026).
- A recipe holds a word through the name text `Recipes.NameNormalized` or through an ingredient. The plurals have no normalized column, so the server reads the catalogue once per call and matches the words against the names and plurals in memory.
- The filters and the words all have to match. "Must have" needs every listed ingredient, "Leave out" none of them.
- A search lists the recipes that hold every word in their name first, then the others. Inside each group, the order the member picked with the sort button (newest first by default), see [Pins and views](pins-and-views.md#sorting). The server answers newest first, and the device sorts. A search shows the sort button but no count of its own, because the status line already says how many recipes match. The server also moves the name matches to the front in memory, with the same word check (`RecipeSorter.HoldsEveryWord`) as the device; it checks the name after normalizing it. The Pinned row is hidden while a search or filter is on.
- The list is always the recipes the member may see: published recipes and the member's own drafts. A draft of someone else never matches, whatever the search.

## On the device

`RecipeLocalSearch` (`RSipe.Lib`) matches a search against the list kept on the device (`RecipeListStore.Recipes`, the whole list as the last `GET /api/v1/recipes` answered it, see [Recipes](recipes.md#the-start-screen-and-fast-start)). That is all it reads: no new storage and no new call. A summary (`RecipeSummary`) holds the name, the types, the ready-in time and the mine flag, but no ingredients and no author id, so the device matches names only, with the server's own name rule (`RecipeQuery.Words` and `RecipeSorter.HoldsEveryWord`). The page orders the matches in the member's sort order, name matches first as for a server answer.

```mermaid
sequenceDiagram
    actor Member
    participant Page as Recipe list (Blazor)
    participant Local as RecipeLocalSearch
    participant API as GET /api/v1/recipes
    Member->>Page: types "kip"
    Page->>Local: NameMatches(list on the device, query)
    Local-->>Page: recipes whose name holds "kip"
    Page-->>Member: cards at once, status "Searching…"
    Page->>API: ?q=kip (after the 300 ms pause)
    alt the server answers
        API-->>Page: the summaries
        Page-->>Member: exactly the server's cards and the count
    else the call fails (no network, server down)
        Page->>Local: Offline(list on the device, query)
        Local-->>Page: name matches narrowed by Type, Ready in, Mine
        Page-->>Member: those cards, "Searching names only"
        Note over Page,API: the retry banner's health check reaches the API again: the search runs again
    end
```

- **Before the answer:** only for a search text with no filter on (the text has at least two letters or digits). The cards show on each key, without the 300 ms pause, and the status line stays "Searching…", so it never shows a count that is about to change. The matches come from the page's render, from the list already read: no HTTP, JSON or script call. A search kept from before (Back from a recipe) that the server has not answered yet shows them in the first render. With a filter on, the page waits for the server: no card shows and then goes. With no list on the device, nothing changes.
- **The server's answer replaces them:** the cards are then exactly the server's results in the member's order. An ingredient-only match shows under the name matches, and a recipe on the device that the server no longer has goes away. An older answer is still dropped (`RecipeSearchState.Request`). The device's matches are not kept in `RecipeSearchState.Results`, which stays "what the server answered", so the filter panel's "Show n recipes" is right.
- **When the search fails** (any answer other than OK or signed out): the cards are the recipes of the list on the device that hold every search word in their name (all of them when only filters are on), narrowed by the filters a summary can check:

| Filter | On the device |
|---|---|
| Type | any of the picked types |
| Ready in | the shortest and the longest time; a recipe without a time drops out when a limit is on, as on the server |
| Mine | `IsMine` |
| One cook, Must have, Leave out, Fits my food rules | not applied: a summary has no author id and no ingredients, and the food rule flag is not kept on the device |

  The status line says "Searching names only". When one of the filters that are not applied is on, it adds "Some filters are off." With no match, or no list on the device, the line stays "Can't search right now. Try again in a moment.". When the retry banner's health check reaches the API again (`OnApiChanged`), the search runs again and the server's answer replaces the device's cards.
- **Later changes of the list:** the device's list is the one the start screen shows. A feature that keeps another list there (for example only the member's own recipes) changes what these matches cover and nothing else: the matching reads only `RecipeListStore.Recipes`.

## API

`GET /api/v1/recipes` answers the whole list without parameters (see [Recipes](recipes.md)). All parameters are optional and are combined with AND. The answer is the same list of summaries.

| Parameter | Value | Meaning |
|---|---|---|
| `q` | text, at most 100 characters | The search text. Under two letters or digits (punctuation does not count) it is ignored, and only the first 10 different words count |
| `by` | `mine`, or a member id | The member's own recipes, or that member's published recipes |
| `types` | the type flags as one number | Any of these types. 0 or an unknown flag gives 400 |
| `ready` | minutes, 1 to 10080 | Ready in at most this many minutes |
| `readymin` | minutes, 1 to 10080, not more than `ready` when both are given | Ready in at least this many minutes. Without it, nothing changes: older apps send `ready` only. A value over `ready` gives 400 |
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

The start screen follows [Fast start](../fast-start.md). The title line with its buttons is plain markup in the first render, and the search box is closed (not rendered) at a start. Nothing is read or sent before the first render: no HTTP, no JSON, no `IJSRuntime`. The type row's width measure (`type-row.js`, loaded through `JSHost.ImportAsync` as `PhotoScript` is) and the ready-in slider exist only once the panel is open. The cooks, the catalogue and the food rules load when the panel opens, not before. A search runs after the first render, only when the member typed one, and the [match on the device](#on-the-device) reads only the list already in memory.

## Failure

A failed search keeps the typed text and the filters. It shows the recipes of the [list on the device](#on-the-device) that match, with the line "Searching names only"; with no match, or no list on the device, it shows no recipe cards and the failure in the status line. When the [retry banner](retry-banner.md)'s health check reaches the API again (it runs at the start and when the app comes back to the foreground), the page runs the search again; otherwise a change of the query does. A 401 on the search, the cooks or the catalogue ends the session as on every recipe call, see [Login](login.md#the-app). When the cooks or the catalogue can't be loaded, the panel says so, shows what did load, and tells the member to close and open Filters to try again: the panel loads its lists each time it opens. When the food rules can't be loaded, the "Fits my food rules" switch is not shown, without a message.

## Files

- `src/RSipe.Lib/Recipes/RecipeQuery.cs`, `RecipeLocalSearch.cs`, `ReadySteps.cs`, `Cook.cs`, `IngredientMatch.cs`, `RecipePaths.cs` and `src/RSipe.Lib/RSipeJsonContext.cs`
- `src/RSipe.App/Recipes/RecipeEndpoints.cs`, `RecipeOrchestrator.cs`
- `src/RSipe.Client/Pages/RecipeList.razor`, `src/RSipe.Client/Components/RecipeSearchBar.razor`, `RecipeFilterPanel.razor`, `ReadySlider.razor`, `IngredientFilterPicker.razor`, `TypePicker.razor`, `IngredientForm.razor`, `RecipeText.cs`
- `src/RSipe.Client/Services/RecipeSearchState.cs`, `RecipeApi.cs`, `TypeRowScript.cs`, `AccountStore.cs` (it calls `RecipeSearchState.Forget`)
- `src/RSipe.Client/wwwroot/css/app.css`, `src/RSipe.Client/wwwroot/js/type-row.js`, `src/RSipe.Client/Resources/Strings.resx`, `Strings.nl.resx`
- `tests/RSipe.Lib.Tests/Recipes/RecipeQueryTests.cs`, `RecipeLocalSearchTests.cs`, `ReadyStepsTests.cs`, `IngredientMatchTests.cs`, `tests/js/type-row.test.mjs`, `tests/RSipe.App.Tests/SearchApiTests.cs`, `SessionEndTests.cs`
