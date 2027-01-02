# More filters

On top of [Search and filters](search.md): five filters (spice at most, easy or fancy, rating, last cooked, source), a "Quick" pick in Ready in, the folded "More filters" row of the sheet, and a search that forgives a typo. The tags they filter on, style and spice, are the author's picks, see [Recipe editor](recipe-editor.md#the-editor) and [Recipe data](recipe-data.md#data). The matching and the API parameters are in [Search: matching and API](search-api.md), the device's matches in [Search on the device](search-on-device.md).

## The sheet

The rows in view, in this order: Cook (the Find page only), Type, Ready in with "Quick", [Diet and Without allergens](diet-and-allergen-filters.md), Spice at most, Easy or fancy, Fits my food rules (only with a diet, an avoid rule or a [spice limit](highest-spice-level.md), or while it is on), Must have, Leave out. Under them one folded row "More filters" ("Meer filters"), with the hint "{n} on" ("{n} aan") while one of its filters is on: Rating, Last cooked, Season, Source and Status (the start screen only). A tap on the row folds and opens it (`aria-expanded` follows), and it is open when the sheet opens with one of its filters on. Season and Status keep their own conditions inside the row: Season shows only with a recipe that has a season on the page's list or a pick, Status only on the start screen with a draft on the list or a pick.

On a wide screen, Type, Ready in and Diet stay open in the sidebar through `RecipeQuickFilters`. The sheet behind More filters contains only the other rows, and its badge counts only those filters. Chips for every active filter, Clear all and the status line stay above the list. The lazy catalogue, cooks and food rules still load only when the sheet opens.

Roel's choice for this layout is [record 25 of Search and filters](../decisions/20261208-search-and-filters.md#25-how-should-the-filters-sheet-look-with-more-filters), with [record 20 of Wide layout](../decisions/20261218-wide-layout.md#20-what-goes-in-homes-sidebar) for the wide sidebar.

## Spice at most

One pick of Not spicy, Mild or Medium ("Niet pittig", "Mild", "Pittig") as toggle chips; a second tap on the picked chip clears it (`PickOne`). A recipe matches when its spice level is the picked one or lower; a recipe without a level drops out. It counts as one filter and has one chip, "Spice: Mild" ("Pittigheid: Mild").

## Easy or fancy

One pick of Easy or Fancy ("Makkelijk", "Uitgebreid"); a second tap clears it. A recipe matches when its style is the picked one; a recipe without a style drops out. One filter, one chip with the style's name.

## Rating

Two chips, "3 stars or more" and "4 stars or more" ("3 sterren of meer", "4 sterren of meer"), one pick; a tap on the picked chip clears it. A recipe matches when the average the card shows is at least the picked stars, so a raw average of 2.95 counts for 3 (the card rounds half up to one decimal); a recipe without ratings drops out. One filter, one chip.

## Last cooked

Under the hint "by who is eating" ("door wie er eet"), two chips, "Not in 4 weeks" and "Never" ("Niet in 4 weken", "Nooit"), one pick; a tap on the picked chip clears it. It reads the [cooked rows](cooked-meals.md) of the people of the [Who's eating](whos-eating.md) pick, the member included (without a pick: the default group). As with [Suggested](whos-eating.md#suggested), a person who does not share their food rules still counts.

- **Not in 4 weeks:** nobody of them had the recipe in the last 4 weeks, the same border as Suggested (`RecipeSorter.HadLatelyDays`), counted from the server's day in UTC (Suggested counts from the device's day, so the two can differ by a day around midnight).
- **Never:** nobody of them has a kept row. Rows are kept for 12 months, so it means not in the last 12 months.
- A person whose "Remember what I ate" switch is off has no rows and counts for nothing.

One filter, one chip ("Not cooked in 4 weeks" or "Never cooked"). The device keeps no rows, so it [can't check this filter](search-on-device.md). The texts at the switch and on the Cooked sheet say that the filter uses the rows too. Roel's choice is [record 8 of Cooked meals](../decisions/20261222-cooked-meals.md#8-whose-meals-does-the-last-cooked-filter-count).

## Source

Three chips, Own recipe, Website and Product ("Eigen recept", "Website", "Product"), any of them; each toggles on its own. A recipe matches when its source is one of the picked ones. Each pick counts as one filter and has its own chip.

## Quick

A chip in the Ready in row ("Snel"). It sets the longest time to 30 minutes and clears the shortest (`ReadySteps.QuickMinutes`); it looks pressed only at exactly that range, and a tap then clears both handles. It counts with Ready in as one filter and has no chip of its own.

## Typo tolerance

A search word of 4 letters or more that is in no recipe name (or its machine translation) the caller may see, and in no name or plural of an ingredient the caller may see, is corrected to the nearest known words, compared with their start: one slip from 4 letters, two from 8, where a slip is a wrong, missing, extra or swapped letter. Only the nearest words stay, at most 3 per word, in alphabetical order. The search then matches any of the corrected words, and the status line says so, one sentence per corrected word: Nothing found for “spagetti”. These have “spaghetti”. ("Niets gevonden voor “spagetti”. Deze hebben “spaghetti”."), the suggestions in quotes and joined with "and" ("en"). A word that is known is never changed, and a word of someone else's draft is never used. The line sits in the same status region as the other status texts and takes its place while corrections are there, so a screen reader announces it once; at 0 results the no-match text follows it. An app from before the typo rule gets the results without the line: the corrections ride in a response header ([matching and API](search-api.md#api)). The app's logs and traces don't hold the search text; Apache's access log does ([Logging](logging.md#what-is-never-sent)).

Roel's choice is [record 26 of Search and filters](../decisions/20261208-search-and-filters.md#26-when-does-the-search-forgive-a-typo).

## Files

- `src/RSipe.Client/Components/RecipeFilterPanel.razor`, `FoldRow.razor`, `PickOne.razor`, `ReadySlider.razor`, `RecipeSearchBar.razor`, `ToggleChip.razor`, `SpiceHint.razor`, `RecipeText.cs`
- `src/RSipe.Client/Services/RecipeSearchState.cs`, `RecipeApi.cs`, `src/RSipe.Client/Pages/RecipeSearchPage.cs`
- `src/RSipe.Lib/Recipes/RecipeQuery.cs`, `SearchWordCorrection.cs`, `SearchCorrection.cs`, `SpiceSuggestion.cs`, `RecipeStyle.cs`, `RecipeSpice.cs`, `LastCooked.cs`, `RecipeListAnswer.cs`
- `src/RSipe.App/Recipes/RecipeOrchestrator.List.cs`, `RecipeEndpoints.cs`
- `tests/RSipe.App.Tests/TagFilterApiTests.cs`, `TypoSearchApiTests.cs`, `LastCookedApiTests.cs`, `TagMarkupTests.cs`, `tests/RSipe.Lib.Tests/Recipes/SearchWordCorrectionTests.cs`, `SpiceSuggestionTests.cs`, `RecipeQueryTests.cs`
