# Search and filters

The start screen and the [Find page](find.md) each have a Filters button and a search button on the title line. The Filters button opens the filters in a popover, and the search button opens the search box. Typing two or more letters or digits narrows the [recipe list](recipes.md) to the recipes that hold the words, in the name or in an ingredient. Filters narrow it by type, season, ready-in time and ingredients that must be in or out, by the cook (the Find page only), by draft or published (the start screen only), and, for a member with a diet or an avoid rule, by whether a recipe fits their [food rules](food-rules.md). The server does the matching: `GET /api/v1/recipes` takes the search and the filters as query parameters. While the server has not answered, and when it can't, the start screen shows the recipes of the [list kept on the device](search-on-device.md) that match by name. The search itself is not stored: a new start begins with no search.

## What the user sees

```mermaid
block-beta
    columns 5
    title["Recipes (2)"] people["(who's eating icon)"] filters["(filters icon, badge 3)"] search["(search icon)"] new["+ New"]
    box["Search recipes: Name or ingredient (x clears)"]:5
    chips["(Dinner x) (Up to 30 min x) (With chicken thigh x) Clear all"]:5
    owner["All (3 dots)"]:3 sort["(sort icon) Newest"]:2
    card1["Kippensoep · (clock) 30 min · Dinner"]:5
    card2["Honey soy chicken · (clock) 30 min · Dinner · Cleo"]:5
```

- **Title line** (the start screen's top row, see [Navigation](navigation.md)): the title with the number of recipes, the round [Who's eating](whos-eating.md) button, a round Filters button, a round search button and the "New" button, in that order from the left, on one line at 360 px in English and in Dutch with a number of up to two digits. Up to 24 rem the title and the number are smaller. Below 26 rem "New" shows its plus alone. At 320 px the buttons may wrap under the title. The Filters and search buttons have an icon and no text. From 26 rem "New" is the visible text of the button that makes a recipe, and its accessible name is always "New recipe". The Filters and search buttons show once the list has a recipe, or while a search is on.
- **Search box:** closed at each start. The search button opens it on its own line under the title line and puts the focus in it (`aria-expanded` and `aria-controls` on the button follow it). Pressing the button again, or Escape in an empty box, closes it and puts the focus back on the button. Closing it empties the text, so the normal list shows again. A kept search text keeps the box open. The search runs 300 ms after the last key, so fast typing sends one call. Under two letters or digits (punctuation does not count) it is not a search and the normal list shows. The clear button empties the box and puts the focus back in it.
- **Filters button:** opens the filters popover. With filters on it has a badge with their number and the accessible name "Filters, 3 on". Each type, each season, each ingredient, the ready-in range and each of the other filters counts as one. `aria-expanded` follows the popover, also when "Show n recipes" closes it.
- **Motion:** the search field drops in 8 px with a fade (150 ms) when it opens, and the popover grows in from its top right corner (200 ms), as the sort menu does. Both go at once when they close. See [Motion](motion.md).
- **The popover** (`RecipeFiltersMenu`) has the sort menu's look and backdrop. It opens under the title line: the width of the column on a phone, 28 rem at the right from 600 px, as tall as its content up to the screen less 11 rem, then it scrolls inside itself; the page behind it does not scroll, except under a banner. It is not modal. Opening puts the focus on the popover, and Tab goes to the first control. A tap outside, Escape, the Filters button, "Show n recipes" and the phone's Back button (`PopupHistory`) close it and put the focus on the Filters button (on the title after "Show n recipes"); Tab out of it closes it too. Leaving the page closes it. It holds five filters, Season only when a recipe has one or one is picked (the [Find page](find.md) adds a Cook group, the start screen a Status group), a food rules switch for some members, and two buttons:

```mermaid
block-beta
    columns 1
    type["Type, any of these: (Dinner) (Lunch) … as many as fit on two lines, then (…)"]
    season["Season, any of these: folded unless one is picked, shown only with a pick or a recipe that has one"]
    ready["Ready in: two-handle slider from the shortest to the longest time of the recipes, shows 'Any time'"]
    status["Status: (All) (Published) (Draft), start screen only"]
    fits["[x] Fits my food rules (only with a diet or an avoid rule)"]
    with["Must have: Add an ingredient + chips"]
    without["Leave out: Add an ingredient + chips"]
    show["Show 3 recipes"]
    clear["Clear all"]
```

- **Type** is the editor's type picker, with the hint "(any of these)". A recipe matches when it has any of the chosen types. The first two lines hold as many types as fit, most common first, with a "…" button at the end of the second line that shows the rest on a third line (see [Recipe editor](recipe-editor.md#the-editor) for how the width is measured).
- **Season** matches any of the picked seasons, see [Seasons](seasons.md#the-filter).
- **Ready in** is a slider with two handles, a shortest and a longest time, and the range as text next to the label: "Any time", "Up to 45 min", "At least 20 min", "20 min to 1 h 15 min" or "Exactly 45 min". The steps grow: 5 minutes up to 1 hour, 15 minutes up to 2 hours, 30 minutes up to 4 hours, hours up to a day, then days up to 7 (`ReadySteps`, `RSipe.Lib`, 46 steps). The slider's two ends are the shortest and the longest ready-in time of the page's whole list, rounded out to a step. A handle at its end means no limit on that side. The handles cannot cross: a handle stops at the other one. With both limits on, the range then reads "Exactly …". Each handle is a native range input, so the arrow keys, Home and End move it. A limit that is on stays on the slider when the list changes. The slider shows only when at least two different times exist, or a limit is on. A recipe with no ready-in time drops out as soon as a limit is on.
- **Must have** and **Leave out** are pickers like the editor's ingredient field, which suggests catalogue names in either language, also by their search words ([Recipe editor](recipe-editor.md#the-editor), page 2), at most 6 at a time. A pick becomes a removable chip. Each list holds at most 10 ingredients, and an ingredient is never in both lists. Escape in an open suggestion list closes only the list.
- **Status** (start screen only): the radio chips All, Published and Draft ("Alles", "Gepubliceerd", "Concept"), All picked by default. It shows only while the list holds a draft or a status filter is on. Published or Draft counts as one filter and shows as a chip.
- **Fits my food rules:** a switch, shown to a member with a diet or an avoid rule, or the [group's](group-food-rules.md). With a pick of people it reads "everyone eating". Help text: a recipe with an unlabelled ingredient stays. It counts as one filter, shows as a chip, and is off at each start.
- **Show n recipes** closes the popover and moves the focus to the title, which holds the count. While the popover is open, the results update under it. **Clear all** removes the search and every filter, and leaves the popover open.
- **Chips:** each filter that is on is a chip under the title line (and the search box, when it is open). A chip removes its filter, and "Clear all" removes everything; the ready-in range is one chip ("Up to 30 min") that removes both handles' limits. After a chip is removed the focus goes to the title, which then shows the focus ring to a keyboard user; after "Clear all" it goes to the Filters button. After "Clear search and filters" (the no-match button) it goes to the search box when it is open, else to the Filters button.
- **The count** is in the title: "Recipes (2)" ([Pins and views](pins-and-views.md#what-the-user-sees)). It shows "(…)" until the server answers the query. After a failed search it is the number of the device's matches, or absent when there are none ([record 19](../decisions/20261208-search-and-filters.md#19-where-is-the-recipe-count-during-a-search)).
- **The status text** is one live region (`role="status"`) under the [line of buttons](pins-and-views.md#what-the-user-sees), always in the page. "Searching…", "{n} recipes" and "1 recipe" are for a screen reader only. "No recipes match", "Searching names only" ("Alleen op naam zoeken"), "Searching names only. Some filters are off." ("Alleen op naam zoeken. Sommige filters staan uit.") and "Can't search right now. Try again in a moment." show on screen. The "names only" texts go with [the device's recipes](search-on-device.md). With no search it holds the list's count. A count names the pick in front when it is not All ("Mine: 4 recipes"), so a tap on that button is announced. With no recipe left, a button "Clear search and filters" shows the normal list again. While a changed query waits for its answer, the text is "Searching…" and the button is gone.
- **Back** from a recipe shows the same search and results, with the search box open when it was. `RecipeSearchState` holds them (and whether the box is open) for the app session. They are forgotten when the session ends (sign-out, leaving RSipe, any 401 while a member was signed in) through `AccountStore.SignedOutAsync` (see [Accounts](accounts.md#the-app)), and on a new start.

## How a search is matched

- The text is normalized as in [Recipe data](recipe-data.md#data) (`TextNormalizer`: lower case, no accents, spaces collapsed; an accent typed as a letter plus a combining mark, a zero-width space and a soft hyphen are dropped) and split into words. A word is a run of letters and digits of any script; any other character, an emoji too, ends it. So "kip, curry", "kip,curry", "(Kip) curry!" and "kip-curry" all search for the words `kip` and `curry`, and "100%" for `100`. A text that has no words, such as "%%", is no search and lists every recipe. Each word must be in the recipe's name, or in the Dutch or English name or plural of one of its ingredients, as part of a word: "kip" finds "Kippensoep" and a recipe with "kipfilet". Words may come in any order. Only the first 10 different words count, which keeps the query small: without that limit, a text of 41 one- and two-letter words took 87 ms at most (same method as in [Speed](#speed), 9 Dec 2026).
- A recipe holds a word through the name text `Recipes.NameNormalized`, through the normalized machine translation of its name (`TextTranslations.TextNormalized`, see [Translations](translations.md)) or through an ingredient. The plurals have no normalized column, so the server reads the catalogue once per call and matches the words against the names and plurals in memory.
- The filters and the words all have to match. "Must have" needs every listed ingredient, "Leave out" none of them.
- A search lists the recipes that hold every word in their name first, then the others. Inside each group, the order the member picked with the sort button (newest first by default), see [Pins and views](pins-and-views.md#sorting). The server answers newest first, and the device sorts. The server also moves the name matches to the front in memory, with the same word check (`RecipeSorter.NameHolds`) as the device; it checks the name, and the machine translation of it, after normalizing. The Pinned row is hidden while a search or filter is on.
- A search starts from the page's recipes (`by=home` or `by=others`), both inside the recipes the member may see: published recipes and the member's own drafts. A draft of someone else never matches, whatever the search.

## On the device

While the server has not answered, and when it fails, the page shows the matches of the list kept on the device: names only, narrowed by type, season, ready-in time and status after a failure. [Search on the device](search-on-device.md) has the rules, the diagram and the status texts.

## API

`GET /api/v1/recipes` answers the whole list without parameters (see [Recipe API](recipe-api.md)). All parameters are optional and are combined with AND. The answer is the same list of summaries.

| Parameter | Value | Meaning |
|---|---|---|
| `q` | text, at most 100 characters | The search text. Ignored under two letters or digits; only the first 10 different words count |
| `by` | `home`, `others`, `mine`, or a member id | `home`: own recipes (drafts too), pinned or added ones and the published ones of [group](groups.md#the-lists) members. `others`: published recipes of the rest. `mine`: own recipes. A member id: that member's published recipes. No `by`: every recipe the member may see (old cached apps use it). Any other word gives 400 |
| `types` | the type flags as one number | Any of these types. 0 or an unknown flag gives 400 |
| `seasons` | the [season bits](seasons.md#the-values) as one number | Any of these seasons. 0 or an unknown bit gives 400 |
| `ready` | minutes, 1 to 10080 | Ready in at most this many minutes |
| `readymin` | minutes, 1 to 10080, not more than `ready` when both are given | Ready in at least this many minutes. Without it, nothing changes: older apps send `ready` only. A value over `ready` gives 400 |
| `with` | up to 10 ingredient ids, comma separated | The recipe has every one |
| `without` | up to 10 ingredient ids, comma separated | The recipe has none |
| `status` | `draft` or `published` | Only drafts (so only the caller's own), or only published recipes. Any other value gives 400 |
| `eating` | `me`, `g{id}` or `u{id},{id}` | Whose [food rules](whos-eating.md#how-the-pick-reaches-the-checks) mark, filter and count dislikes. Without it, the default group. 400 for another shape, 404 for a group or person that is not the caller's |
| `fits` | `1` (or `0`, which is the same as leaving it out) | The recipe does not break the caller's [food rules](food-rules.md): the list leaves out the recipes with `breaksRules`, except those with `fitsWithSwaps` ([Swaps](swaps.md#the-recipe-list)). Without rules it changes nothing. Any other value gives 400 |

`GET /api/v1/recipes/cooks` lists the members of the cook filter: `[{"id":3,"name":"Bas"}]`, by name.

A value that is out of range, too long, too many or malformed answers 400 with ProblemDetails that names the parameter, such as "The search is not valid: ready is not a number of minutes from 1 to 10080." A repeated id in a list counts once. The server does not check that an ingredient is not in both `with` and `without`: such a query matches nothing. The server logs only the reason, as a warning like the other 400s (`Recipe list: search rejected, by is not mine, home, others or a member id`). The search text is in no app log and not in OpenObserve: the span shows the query string as `Redacted` ([Logging](logging.md#what-is-never-sent)), and `SearchApiTests` checks that no app log line holds it. Apache's own access log for rsipe.com does hold the query string of each request, so the search text of every search, on the start screen and on the Find page: both `CustomLog` lines of its vhost use the `combined` format, which logs the whole request line. Roel keeps it that way ([record 8 of Logging and monitoring](../decisions/20261207-logging-and-monitoring.md#8-may-apaches-access-log-for-rsipecom-keep-the-query-string)).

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
    Page-->>Member: "Recipes (3)" and the cards
```

## Speed

A search must answer in under 100 ms on 2000 recipes: [Search speed](search-speed.md) has the measurements and the query plans.

## Fast start

The start screen follows [Fast start](../fast-start.md). The title line with its buttons is plain markup in the first render, and the search box is closed (not rendered) at a start. Nothing is read or sent before the first render: no HTTP, no JSON, no `IJSRuntime`. The type row's width measure (`type-row.js`, loaded with `JSHost.ImportAsync`) and the ready-in slider exist only once the popover is open. The cooks (on the Find page only) and the catalogue load when it opens, not before. The food rules load then too, unless the page has them: the start screen loads them after its first render when the Who's eating button or the "Suggested" order needs them, and the Find page when its order is "Suggested". A search runs after the first render, only when the member typed one; the [match on the device](search-on-device.md) reads the list already in memory.

## Failure

A failed search keeps the typed text and the filters, and shows the device's matches ([On the device](search-on-device.md)). A recipe list call (a search, and the start screen's and the Find page's lists) that gets no answer within 10 seconds (`RecipeApi.ListTimeout`, the limit of the health check) counts as failed; `GET /api/v1/me` has the same 10 seconds (`AccountApi.MeTimeout`, see [Accounts](accounts.md#the-app)); the other calls give up after the HttpClient's 30 seconds. A 401 on the search, the cooks or the catalogue ends the session as on every recipe call, see [Accounts](accounts.md#the-app). When the cooks or the catalogue can't be loaded, the popover says so, shows what did load, and tells the member to close and open Filters to try again: it loads its lists each time it opens. When the food rules can't be loaded, the "Fits my food rules" switch is not shown, without a message.

## Files

- `src/RSipe.Lib/Recipes/RecipeQuery.cs`, `RecipeScope.cs`, `RecipeLocalSearch.cs`, `ReadySteps.cs`, `Cook.cs`, `IngredientMatch.cs`, `RecipeStatus.cs`, `RecipePaths.cs` and `src/RSipe.Lib/RSipeJsonContext.cs`
- `src/RSipe.App/Recipes/RecipeEndpoints.cs`, `RecipeOrchestrator.cs`, `RecipeOrchestrator.List.cs`
- `src/RSipe.Client/Pages/RecipeList.razor`, `RecipeSearchPage.cs` (shared with the [Find page](find.md)), `src/RSipe.Client/Services/RetryLoop.cs` (the retry schedule of the lists and searches), `src/RSipe.Client/Components/RecipeSearchBar.razor`, `RecipeFiltersMenu.razor`, `PopupMenuBase.cs`, `RecipeFilterPanel.razor`, `ReadySlider.razor`, `IngredientFilterPicker.razor`, `TypePicker.razor`, `IngredientForm.razor`, `ChoiceChips.razor`, `RecipeText.cs`
- `src/RSipe.Client/Services/RecipeSearchState.cs`, `RecipeApi.cs`, `TypeRowScript.cs`, `AccountStore.cs` (it calls `RecipeSearchState.Forget` and `FindSearchState.Forget`)
- `src/RSipe.Client/wwwroot/css/search-and-recipe-page.css`, `src/RSipe.Client/wwwroot/css/menus-and-settings.css` (the filters popover), `src/RSipe.Client/wwwroot/js/type-row.js`, `src/RSipe.Client/Resources/Strings.resx`, `Strings.nl.resx`
- `tests/RSipe.Lib.Tests/Recipes/RecipeQueryTests.cs`, `RecipeLocalSearchTests.cs`, `ReadyStepsTests.cs`, `IngredientMatchTests.cs`, `tests/js/type-row.test.mjs`, `tests/RSipe.App.Tests/SearchApiTests.cs`, `SearchFilterApiTests.cs`, `Support/SearchApiBase.cs`, `RecipeApiListTimeoutTests.cs`, `SessionEndTests.cs`, `ListHeaderMarkupTests.cs`, `RecipeSearchStateTests.cs`
