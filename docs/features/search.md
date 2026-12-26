# Search and filters

The start screen and the [Find page](find.md) each have a Filters button and a search button on the title line. The Filters button opens the filters in a [sheet](sheets.md), and the search button opens the search box. Typing two or more letters or digits narrows the [recipe list](recipes.md) to the recipes that hold the words, in the name or in an ingredient. Filters narrow it by type, season, ready-in time and ingredients that must be in or out, by the cook (the Find page only), by draft or published (the start screen only), by spice level, style, rating, source and last cooked ([More filters](more-filters.md)), by [diet and allergens](diet-and-allergen-filters.md), and, for a member with a diet, an avoid rule or a [spice limit](highest-spice-level.md), by whether a recipe fits their [food rules](food-rules.md). The server does the matching: `GET /api/v1/recipes` takes the search and the filters as query parameters ([matching and API](search-api.md)). While the server has not answered, and when it can't, the start screen shows the recipes of the [list kept on the device](search-on-device.md) that match by name. The search itself is not stored: a new start begins with no search.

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
- **Filters button:** opens the filters sheet. With filters on it has a badge with their number and the accessible name "Filters, 3 on". Each type, season, allergen, source and ingredient, the ready-in range and each of the other filters counts as one. `aria-expanded` follows the sheet, also when "Show n recipes" closes it.
- **Motion:** the search field drops in 8 px with a fade (150 ms) when it opens, and the sheet slides in as every [sheet](sheets.md). Both go at once when they close. See [Motion](motion.md).
- **The sheet** (`RecipeFiltersMenu`) closes with its cross, Escape, a tap beside it, "Show n recipes" and the phone's Back button (`PopupHistory`), and puts the focus back on the Filters button (on the title after "Show n recipes"). Leaving the page closes it. Its rows in view are Type, Ready in, [Diet and Without allergens](diet-and-allergen-filters.md), Spice at most, Easy or fancy, a food rules switch for some members, Must have and Leave out, with the Find page's Cook group first and the start screen's Status group under the folded "More filters" row next to Rating, Last cooked, Season and Source; two buttons stay in view at the bottom. [More filters](more-filters.md#the-sheet) has the layout and the new rows:

```mermaid
block-beta
    columns 1
    type["Type, any of these: (Dinner) (Lunch) … as many as fit on two lines, then (…)"]
    ready["Ready in: two-handle slider from the shortest to the longest time of the recipes, with a Quick chip"]
    diet["Diet: (Vegan) (Vegetarian) (Pescatarian)"]
    allergens["Without allergens (folded), and the line about labels"]
    spice["Spice, at most: (Not spicy) (Mild) (Medium)"]
    stylepick["Easy or fancy: (Easy) (Fancy)"]
    fits["[x] Fits my food rules (only with a diet, an avoid rule or a spice limit)"]
    with["Must have: Add an ingredient + chips"]
    without["Leave out: Add an ingredient + chips"]
    more["More filters (folded, '{n} on'): Rating, Last cooked, Season, Source, Status (start screen)"]
    show["Show 3 recipes"]
    clear["Clear all"]
```

- **Type** is the editor's type picker, with the hint "(any of these)". A recipe matches when it has any of the chosen types. The first two lines hold as many types as fit, most common first, with a "…" button at the end of the second line that shows the rest on a third line (see [Recipe editor](recipe-editor.md#the-editor) for how the width is measured).
- **Season** matches any of the picked seasons, see [Seasons](seasons.md#the-filter). It sits under the folded "More filters" row, with Rating, Last cooked, Source and Status.
- **Ready in** is a slider with two handles, a shortest and a longest time, and the range as text next to the label: "Any time", "Up to 45 min", "At least 20 min", "20 min to 1 h 15 min" or "Exactly 45 min". The steps grow: 5 minutes up to 1 hour, 15 minutes up to 2 hours, 30 minutes up to 4 hours, hours up to a day, then days up to 7 (`ReadySteps`, `RSipe.Lib`, 46 steps). The slider's two ends are the shortest and the longest ready-in time of the page's whole list, rounded out to a step. A handle at its end means no limit on that side. The handles cannot cross: a handle stops at the other one. With both limits on, the range then reads "Exactly …". Each handle is a native range input, so the arrow keys, Home and End move it. A tap on the bar moves the nearest handle (midway between two, the longest time's). In a Windows contrast theme the slider is drawn in system colours. A limit that is on stays on the slider when the list changes. The slider shows only when at least two different times exist, or a limit is on. A recipe with no ready-in time drops out as soon as a limit is on.
- **Must have** and **Leave out** are pickers like the editor's ingredient field, which suggests catalogue names in either language, also by their search words ([Recipe editor](recipe-editor.md#the-editor), page 2), at most 6 at a time. A pick becomes a removable chip. Each list holds at most 10 ingredients, and an ingredient is never in both lists. Escape in an open suggestion list closes only the list, and Tab closes it too; a mouse press outside does not ([record 13 of Buttons and focus](../decisions/20261213-buttons-and-focus.md#13-do-the-ingredient-suggestions-close-when-you-leave-the-field)). A word without a match shows "No ingredient matches.". A hidden status region says a pick and a removal ("{name} picked.", "{name} removed."), and with the last pick that the list is full.
- **Status** (start screen only): the radio chips All, Published and Draft ("Alles", "Gepubliceerd", "Concept"), All picked by default. It shows only while the list holds a draft or a status filter is on. Published or Draft counts as one filter and shows as a chip.
- **Fits my food rules:** a switch, shown to a member with a diet, an avoid rule or a [spice limit](highest-spice-level.md), or the [group's](group-food-rules.md). With a pick of people it reads "everyone eating". An (i) beside the switch opens the help: a recipe with an unlabelled ingredient stays, and so does one that fits with a variation or swaps, but not one above the spice limit. It counts as one filter, shows as a chip, and is off at each start.
- **Show n recipes** closes the sheet and moves the focus to the title, which holds the count. A filter applies at once, so the results update behind the sheet. **Clear all** removes the search and every filter, and leaves the sheet open.
- **Chips:** each filter that is on is a chip under the title line (and the search box, when it is open). A chip removes its filter, and "Clear all" removes everything; the ready-in range is one chip ("Up to 30 min") that removes both handles' limits. After a chip is removed the focus goes to the title, which then shows the focus ring to a keyboard user; after "Clear all" it goes to the Filters button. After "Clear search and filters" (the no-match button) it goes to the search box when it is open, else to the Filters button.
- **The count** is in the title: "Recipes (2)" ([Pins and views](pins-and-views.md#what-the-user-sees)). It shows "(…)" until the server answers the query. After a failed search it is the number of the device's matches, or absent when there are none ([record 19](../decisions/20261208-search-and-filters.md#19-where-is-the-recipe-count-during-a-search)).
- **The status text** is one live region (`role="status"`) under the [line of buttons](pins-and-views.md#what-the-user-sees), always in the page. "Searching…", "{n} recipes" and "1 recipe" are for a screen reader only. "No recipes match", "Searching names only" ("Alleen op naam zoeken"), "Searching names only. Some filters are off." ("Alleen op naam zoeken. Sommige filters staan uit.") and "Can't search right now. Try again in a moment." show on screen. A corrected typo shows its line there instead, see [More filters](more-filters.md#typo-tolerance). The "names only" texts go with [the device's recipes](search-on-device.md). With no search it holds the list's count. A count names the pick in front when it is not All ("Mine: 4 recipes"), so a tap on that button is announced. With no recipe left, a button "Clear search and filters" shows the normal list again. When the search finds recipes and Mine, Others or "Suggested" hides them all, the status says so instead of "No recipes match": "No recipes here for this choice." or "No recipe fits everyone who is eating.", on the Find page too. While a changed query waits for its answer, the text is "Searching…" and the button is gone.
- **Back** from a recipe shows the same search and results, with the search box open when it was. `RecipeSearchState` holds them (and whether the box is open) for the app session. They are forgotten when the session ends (sign-out, leaving RSipe, a 401 that ends the session) through `AccountStore.SignedOutAsync` (see [Accounts](accounts.md#the-app)), and on a new start.

## On the device

While the server has not answered, and when it fails, the page shows the matches of the list kept on the device: names only, narrowed by type, season, ready-in time, spice, style, rating, source and status after a failure. A recipe that only this device has is matched the same way also after the answer. [Search on the device](search-on-device.md) has the rules, the diagram and the status texts.

## Speed

A search must answer in under 100 ms on 2000 recipes: [Search speed](search-speed.md) has the measurements and the query plans.

## Fast start

The start screen follows [Fast start](../fast-start.md). The title line with its buttons is plain markup in the first render, and the search box is closed (not rendered) at a start. Nothing is read or sent before the first render: no HTTP, no JSON, no `IJSRuntime`. The type row's width measure (`type-row.js`, loaded with `JSHost.ImportAsync`) and the ready-in slider exist only once the filters sheet is open. The cooks (on the Find page only) and the catalogue load when it opens, not before. The food rules load then too, unless the page has them: the start screen loads them after its first render when the Who's eating button or the "Suggested" order needs them, and the Find page when its order is "Suggested". A search runs after the first render, only when the member typed one; the [match on the device](search-on-device.md) reads the list already in memory.

## Failure

A failed search keeps the typed text and the filters, and shows the device's matches ([On the device](search-on-device.md)). A recipe list call (a search, and the start screen's and the Find page's lists) that gets no answer within 10 seconds (`RecipeApi.ListTimeout`, the limit of the health check) counts as failed; `GET /api/v1/me` has the same 10 seconds (`AccountApi.MeTimeout`, see [Accounts](accounts.md#the-app)); the other calls give up after 30 seconds (`ApiClient.Timeout`, see [Calls to the API](connection.md#calls-to-the-api)). A 401 on the search, the cooks or the catalogue ends the session as on every recipe call, see [Accounts](accounts.md#the-app). When the cooks or the catalogue can't be loaded, the sheet says so, shows what did load, and tells the member to close and open Filters to try again: it loads its lists each time it opens. When the food rules can't be loaded, the "Fits my food rules" switch is not shown, without a message.

## Files

- The files of the API are in [Search: matching and API](search-api.md#files)
- `src/RSipe.Lib/Recipes/RecipeQuery.cs`, `RecipeScope.cs`, `RecipeLocalSearch.cs`, `ReadySteps.cs`, `Cook.cs`, `IngredientMatch.cs`, `RecipeStatus.cs`, `RecipePaths.cs` and `src/RSipe.Lib/RSipeJsonContext.cs`
- `src/RSipe.Client/Pages/RecipeList.razor`, `RecipeSearchPage.cs` (shared with the [Find page](find.md)), `src/RSipe.Client/Services/RetryLoop.cs` (the retry schedule of the lists and searches), `src/RSipe.Client/Components/RecipeSearchBar.razor`, `RecipeFiltersMenu.razor`, `PopupMenuBase.cs`, `RecipeFilterPanel.razor`, `ReadySlider.razor`, `IngredientFilterPicker.razor`, `TypePicker.razor`, `IngredientForm.razor`, `ChoiceChips.razor`, `RecipeText.cs`
- `src/RSipe.Client/Services/RecipeSearchState.cs`, `RecipeApi.cs`, `TypeRowScript.cs`, `AccountStore.cs` (it calls `RecipeSearchState.Forget` and `FindSearchState.Forget`)
- `src/RSipe.Client/wwwroot/css/search-and-recipe-page.css`, `src/RSipe.Client/wwwroot/css/share-dialog-and-recipe-list.css` (`.sheet`, [Sheets](sheets.md)), `menus-and-settings.css` (the panel's groups), `editor-fields-and-notices.css` (the slider), `src/RSipe.Client/wwwroot/js/app.js` (a tap on the slider's bar), `tests/js/app-range.test.mjs`, `src/RSipe.Client/wwwroot/js/type-row.js`, `src/RSipe.Client/Resources/Strings.resx`, `Strings.nl.resx`
- `tests/RSipe.Lib.Tests/Recipes/RecipeQueryTests.cs`, `RecipeLocalSearchTests.cs`, `ReadyStepsTests.cs`, `IngredientMatchTests.cs`, `tests/js/type-row.test.mjs`, `tests/RSipe.App.Tests/RecipeApiListTimeoutTests.cs`, `SessionEndTests.cs`, `ListHeaderMarkupTests.cs`, `RecipeSearchStateTests.cs`
