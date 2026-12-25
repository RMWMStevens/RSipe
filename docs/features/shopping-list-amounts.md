# Shopping list amounts

How the shopping list adds up the amounts, shows the whole packs and applies the variation and the swaps, of [the shopping list](shopping-list.md). The page itself, what is kept on the device, fast start and the words and access are on that page.

## How the amounts are added

`ShoppingSum.Of` (`RSipe.Lib`) takes the picked recipes, each as `ShoppingVariation.Apply` reads it (see "Variations and swaps"), and returns the lines and the staples.

```mermaid
flowchart LR
    A[Picked recipe: variation and swaps applied, at its servings] --> B[Scaling.Scale each ingredient line]
    B --> C[Group by catalogue ingredient id]
    C --> D[Normalize units]
    D --> E[Add amounts of the same unit]
    E --> F[Section, then name]
```

- A line is one catalogue ingredient (`Ingredient.Id`), across recipes and within one recipe: an onion in two recipes, or "2 onions" and "100 g onion" in one. An ingredient a cook typed into a recipe is in the catalogue too, without a section: its line shows under "Other".
- Amounts are scaled with `Scaling.Scale`, as on the recipe page, so the sum of a recipe in batches uses the same amounts the page shows, also at half a batch. A line marked "don't scale" stays as written. A value kept before batches (26 pieces for a yield of 25) sums as the nearest batch value (`ServingRules.Fit`).
- Units that mean the same add up: grams and kilograms, millilitres and litres, "piece" and no unit. Tablespoons, teaspoons and pinches add only with themselves. A different unit stays beside the first: "3½ onions + 100 g". The count comes first, then grams, millilitres, tablespoons, teaspoons and pinches.
- 1000 g or more shows as kg and 1000 ml or more as l, rounded to 0.01. The name follows the first amount, so its plural does too ("3 onions + 100 g", "500 g chicken + 2 tbsp").
- A line with no amount adds none. When no recipe gives an amount, the line shows the name alone.
- A staple's amounts add up the same way, and show once it has moved onto the list.

The text for Share and Copy is one line per item in screen order, in the app's language, with no bullets, no headings and no notes (`ShoppingLineText.Export`). Windows turns the new lines into CR LF on the clipboard.

## Packs

An ingredient sold in fixed packs has a pack size in the catalogue ([seed list](recipe-data.md#seed-list)). Its line then ends with the whole packs that cover it, on the screen and in the exported text: "300 g butter (2 × 250 g)", "7 eggs (2 × 6)", "1.2 kg flour (2 × 1 kg)".

```mermaid
flowchart TD
    Line[A summed line] --> Size{"Pack size, and an amount in its unit?"}
    Size -->|no| Plain["The line as before"]
    Size -->|yes| Round["Total as the line shows it (0.01, of a kg or l from 1000)"]
    Round --> Count["Total ÷ pack, rounded up"]
    Count --> Show["Line (count × pack)"]
```

- Only the amount in the pack's unit counts: g with kg, ml with l, or pieces with no unit. Tablespoons, teaspoons, pinches and another unit stay beside and add no pack: "300 ml cream + 1 tbsp (2 × 200 ml)". A line with none of the pack's unit has no packs.
- The packs cover the sum of all recipes. The lines behind a tap show what each recipe needs, with no packs.
- A staple gets packs by the same rule once it is on the list.

## Variations and swaps

The list stores what the cook was shown, not the lines: the variation, and whether the swaps were on. The shopping page applies them each time it opens, with the recipe page's own code (`ShoppingVariation.Apply` calls `RecipeSwaps.Apply`), so the list follows a recipe's edits and a change of the member's rules.

```mermaid
flowchart TD
    Pick[A pick: variation, name, swaps off?] --> Find{Which variation?}
    Find -->|none| Fit["FitVariation.Pick for the member's and guests' rules, else the original"]
    Find -->|author's| Match["By number when the name there is the same, else by name"]
    Find -->|contributed| Own["By its own number"]
    Match -->|not found| Gone["The original, with a notice"]
    Own -->|not found| Gone
    Fit --> Apply
    Match --> Apply
    Own --> Apply
    Gone --> Apply
    Apply{"Swaps off, or rules or swaps missing?"} -->|yes| Plain["RecipeVariations.Apply"]
    Apply -->|no| Swapped["RecipeSwaps.Apply"]
    Plain --> Sum[ShoppingSum.Of]
    Swapped --> Sum
```

- **What Add stores** (`ShoppingVariation.PickOf`): the variation number shown, and for an author's variation its name; the swaps are off when the member picked Original or turned them off with "Show without swaps" ([Swaps](swaps.md)). The original with the swaps on is stored as "as the recipe opens" (2 fields), which follows the member's rules: a fitting variation (the author's first, else a contributed one), else the original.
- **A variation that moved or is gone:** the numbers of an author's variations are positions, so a reorder must not change what is bought: the number counts when the name there is the same, else the variation is found by its name. A contributed variation is matched by its own number; one that is gone or hidden as "Needs an update" counts as gone. A gone variation falls back to the recipe as written (swaps per the stored state), and the page says "The variation you added of {recipe} is gone, so the list uses the original recipe." The match uses the recipe as the API sent it, before a translation (`TranslationChoice.View`).
- **Waiting for the rules:** the page shows no lines until the recipes, the food rules, the swaps and the [At home list](at-home.md) are in or failed, so it never shows unswapped lines first. It sums again when the rules or the swaps change while it is open (`FoodRulesStore.Changed`, `SwapStore.Changed`), and loads forgotten rules again. A member whose rules avoid nothing needs no swaps. The page waits on the load tasks, not on the stores' flags, so a reload that fails after a group change ends the wait too, and the rules still in memory (marked old) are used. When the rules or the swaps could not be loaded, the page shows the recipe page's `FoodRulesNotice` (for the rules: "…so the list shows the ingredients without swaps.") with "Try again" and sums without swaps meanwhile; offline at the start the lines come without swaps, as on the recipe page.
- **Guests:** a recipe with [guest rules](guest-rules.md) is summed with the member's rules made as strict as the guests', and the page also waits for its meals and the swaps.
- **A swapped line** has the new ingredient's shop section, staple flag and pack size, which `GET /api/v1/swaps` sends (`toSection`, `toIsStaple`, `toPack` of `CatalogueSwap`; older clients ignore them). A swapped staple goes under "You'll also need".
- **Not covered:** picking or changing a variation on the shopping page (change it on the recipe page and Add again), a variation stored with a week plan meal, food rule marks on the list, the Print row and the [share page](share-links.md) (as written, on purpose; the browser's own print keeps the swaps), and notes in the exported text.

## What is at home

The sum takes off what is on the [At home list](at-home.md) (`AtHomeSubtract`, called from `ShoppingSum.Of` with the list's items). Per ingredient, over all recipes together and after variations and swaps: the same units subtract as they are (1000 g needed, 750 g at home leaves 250 g, and the packs follow the rest); different units compare through the grams of `LineWeight.Grams` (the grams per piece or per cup), and a remainder keeps the need's units, scaled by the part that is left. When the comparison cannot be made, when an item has no amount, or when the recipes give none, what is at home counts as enough. An ingredient with rows at home comes back in `ShoppingResult.AtHome` with what is there, and shows under "You have at home", also when part of the need is left to buy, so the member sees why the line's amount is lower and can tap for the full amount. A tap (an id in the moved set) puts its full amount on the list. A staple with rows at home keeps its rest as a normal line to buy, not under "You'll also need". The per-recipe parts keep the full need. Ready-to-eat items never reach the sum.

## Files

- The sums: `src/RSipe.Lib/Shopping/ShoppingSum.cs` (with its records `ShoppingRecipe`, `ShoppingAmount`, `ShoppingPart`, `ShoppingPacks`, `ShoppingLine` and `ShoppingResult`), `src/RSipe.Lib/Recipes/Scaling.cs`, `src/RSipe.Lib/Recipes/ServingRules.cs` (`Fit`), `src/RSipe.Lib/Shopping/ShoppingLineText.cs` (`Export`), `tests/RSipe.Lib.Tests/Shopping/ShoppingSumTests.cs`
- What is at home: `src/RSipe.Lib/Shopping/AtHomeSubtract.cs`, `src/RSipe.Lib/Shopping/ShoppingAtHome.cs`, `src/RSipe.Lib/Recipes/LineWeight.cs` (the `Grams` overload), `src/RSipe.Lib/AtHome/`, `tests/RSipe.Lib.Tests/Shopping/AtHomeSubtractTests.cs` and `ShoppingSumAtHomeTests.cs`
- Packs: `src/RSipe.Lib/Recipes/PackSize.cs`, `src/RSipe.Lib/Recipes/RecipeIngredientLine.cs` (`Pack`), `tests/RSipe.Lib.Tests/Shopping/ShoppingPacksTests.cs`
- Variations and swaps: `src/RSipe.Lib/Shopping/ShoppingVariation.cs`, `src/RSipe.Lib/Swaps/RecipeSwaps.cs`, `src/RSipe.Lib/Swaps/CatalogueSwap.cs`, `src/RSipe.Lib/Food/FitVariation.cs`, `src/RSipe.App/Swaps/SwapOrchestrator.cs`, `tests/RSipe.Lib.Tests/Shopping/ShoppingVariationTests.cs` and `ShoppingSwapSumTests.cs`
