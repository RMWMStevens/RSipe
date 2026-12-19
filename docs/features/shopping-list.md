# Shopping list

A member picks recipes and the app adds up what to buy. "Add to shopping list" on a recipe puts it on the list at the servings shown, with the variation shown and the member's [swaps](swaps.md): the list sums the lines as the recipe page shows them. The shopping page, `/app/shopping`, shows the recipes and one list of lines, grouped by the part of the supermarket they are in. The list can be shared as text or copied.

The list lives on the device, in `localStorage`. It has no API of its own, no table and no migration. The page reads each picked recipe through the existing `GET` call, and the member's food rules and the swaps through the calls the recipe page uses.

## What the user sees

```mermaid
block-beta
    columns 4
    space header["RSipe"]:2 account["List (2) and account buttons"]
    back["‹ Back"] title["Shopping list"]:3
    recipes["Recipes (2): name, − 6 people +, remove"]:4
    export["Share list"]:2 copy["Copy list"]:2
    buy["To buy"]:4
    section["Vegetables and fruit"]:4
    line["▸ 3½ onions + 100 g (tap for the recipes)"]:4
    staples["You'll also need: salt (tap to put it on the list)"]:4
    clear["Clear list"]:4
```

- **On the recipe page**, the "Add to shopping list" row of the [plus menu](recipe-page.md#the-plus-menu) in the top row adds the recipe at the servings shown. A line under the top row says what happened and has an "Open the list" button beside it ([no text links](navigation.md#no-text-links)): "On your shopping list for 4 people, Vegan, with swaps.", "Changed to 6 people, Vegan on your shopping list." (the recipe was there with other servings, another variation or another swaps state), "Already on your shopping list for 6 people." (nothing changed), or "Your shopping list holds 20 recipes already. Remove one first.". The line names the variation shown, and "with swaps" when a swap was made. A draft has no "+". The recipe is on the list once, whatever its variation: its count is its servings, changed with the stepper below ([record 9](../decisions/20261210-shopping-list.md#9-how-does-a-member-count-a-recipe-twice-on-the-shopping-list)), and an Add with another variation or swaps state replaces the first ([record 10](../decisions/20261210-shopping-list.md#10-what-does-a-second-add-do-when-the-cook-shows-another-variation-of-a-recipe-on-the-list)). See "Variations and swaps" below.
- **From the week plan**, the button "Add these days to the shopping list" puts each recipe cooked on the 7 days shown on the list, at its servings (a recipe cooked twice gets the sum) through the same `ShoppingStore.Set(recipeId, servings)` as the stepper ([Week plan](week-plan.md)). A new recipe is added as the recipe opens; one on the list keeps its variation and swaps state.
- **The shopping list button** in the top bar, a bulleted-list icon, sits next to the account button while someone is signed in, and the [week plan](week-plan.md) button (a calendar icon) sits before it. The "Add to shopping list" row draws the same icon. The button shows how many recipes are on the list, and nothing for an empty list. Its label names the number for a screen reader ("Shopping list, 2 recipes").
- **The recipes** have a servings stepper (− and +, from `RecipeRules.YieldMin` to `YieldMax`, 1 to 1000) and a remove button. The recipe name links to the recipe, and a line under it names the variation and says "with swaps" when a swap was made ("Vegan, with swaps"). The stepper keeps the variation and the swaps state. A recipe in pieces counts [batches](scaling.md#batches) instead: the stepper goes ½, 1, 2, 3 …, shows "2 batches (50 pieces)", and its buttons say "Fewer batches for Test cookies". The status line on the recipe page and the lines behind a tap name batches too ("Test cookies (2 batches): 500 g flour").
- **The lines** are in sections in the order of the supermarket (`SupermarketSection`), with "Other" last for an ingredient without a section. Inside a section they sort by the ingredient's name in the app's language (the singular, even when the line shows a plural). The section headings exist in the app only. A tap on a line opens a list of the recipes behind it: "Pasta carbonara (6 people): 1½ onions", and for a line a variation or a swap put in place of another "Pasta carbonara (6 people): 100 g plant butter, instead of butter". Share and Copy stay plain ([record 12](../decisions/20261210-shopping-list.md#12-does-the-shopping-page-show-what-was-changed)).
- **"You'll also need…"** holds the staples (salt, oil and the like: `IsStaple` in the catalogue). They are not on the list or in the exported text, as a cook has them. A tap on one moves it onto the list, in its section with its amount.
- **Share list** opens the share sheet where the browser has one. **Copy list** puts the text on the clipboard. When the clipboard refuses, the text shows in a read-only field to copy by hand.
- **Clear list** asks "Clear the whole list?" first, then empties the list, and the staples that were moved onto it are forgotten.
- An empty list says how to add a recipe.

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

## What is kept on the device

The list is plain text in `localStorage` (`rsipe.shopping`, `ShoppingText`): a version (`v1`), then the moved staples as ingredient ids, then one record per recipe, separated by the control characters RS (U+001E) and US (U+001F), as `CookingText` does. A record has 2 fields (the recipe id and the servings) for a pick that reads "as the recipe opens" with the swaps on, which is every record made before variations were kept. Any other pick has 5: the id, the servings, the variation number (empty for "as the recipe opens"), the variation's name (an author's variation only) and `1` when the swaps are off, else `0`. The servings are a whole number, or a half with a full stop (`12.5` for half a batch of 25). The release before skips a record with a half batch or with 5 fields and keeps the others. A damaged record is skipped and never takes the others along. No food rule, swap or swapped line is kept: food rules stay in memory ([Food rules](food-rules.md)).

- The list holds at most 20 recipes (`ShoppingList.Max`). The 21st is refused with a message.
- Adding a recipe that is on the list replaces its pick (`ShoppingList.Set(ShoppingPick)`); the stepper and the week plan change only the servings (`Set(recipeId, servings)`). Removing the last recipe also puts the moved staples back.
- A moved staple stays on the list until "Clear list" or until the last recipe leaves it.
- Every end of a session forgets the list (`ShoppingStore.Clear`, called by `AccountStore.SignedOutAsync`, see [Accounts](accounts.md#the-app)): the list names recipes, and a recipe may be a draft.
- The list does not follow a recipe's changes. The page loads each recipe fresh when it opens, so it always sums what the recipe says now. A recipe that is gone, or is a draft again, drops off the list with the notice "A recipe on your list was deleted or is a draft again, so it was taken off the list.". A 401 ends the session and forgets the list, as on every page. Any other failure keeps the list and shows "Can't load your shopping list right now." with "Try again". The page follows the account: while nobody is signed in, also when the session ends with the page open, it shows the sign-in notice (or "Sign-in is coming soon" where the login is off) instead of the list. When the API can't be reached, a recipe on the list is read from its [offline copy](offline-recipes.md#reading-a-copy), with the line "No connection: this is the copy kept on this device."; a recipe with no copy shows the failure for the whole list.

The list belongs to one window, as the [cooking places](cooking-mode-details.md#the-place-is-kept) do: a window writes the whole list at its next change.

## Translated recipes

The recipe name shows in the reader's language, as the recipe page shows it, and follows the choice made there ("Show original"). The ingredient names are the catalogue's, in the reader's language; a member-added ingredient has its other-language name from the translation sweep. See [Translations](translations.md).

## Variations and swaps

The list stores what the cook was shown, not the lines: the variation, and whether the swaps were on. The shopping page applies them each time it opens, with the recipe page's own code (`ShoppingVariation.Apply` calls `RecipeSwaps.Apply`), so the list follows a recipe's edits and a change of the member's rules.

```mermaid
flowchart TD
    Pick[A pick: variation, name, swaps off?] --> Find{Which variation?}
    Find -->|none| Fit["FitVariation.Pick for the member's rules, else the original"]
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

- **What Add stores** (`ShoppingVariation.PickOf`): the variation number shown, and for an author's variation its name; the swaps are off when the member picked Original or turned them off in cooking mode ([Swaps](swaps.md)). The original with the swaps on is stored as "as the recipe opens" (2 fields), which follows the member's rules: a fitting variation of the author's, else the original.
- **A variation that moved or is gone:** the numbers of an author's variations are positions, so a reorder must not change what is bought: the number counts when the name there is the same, else the variation is found by its name. A contributed variation is matched by its own number; one that is gone or hidden as "Needs an update" counts as gone. A gone variation falls back to the recipe as written (swaps per the stored state), and the page says "The variation you added of {recipe} is gone, so the list uses the recipe as written." The match uses the recipe as the API sent it, before a translation (`TranslationChoice.View`).
- **Waiting for the rules:** the page shows no lines until the recipes, the food rules and the swaps are in or failed, so it never shows unswapped lines first. It sums again when the rules or the swaps change while it is open (`FoodRulesStore.Changed`, `SwapStore.Changed`), and loads forgotten rules again. A member whose rules avoid nothing needs no swaps. The page waits on the load tasks, not on the stores' flags, so a reload that fails after a group change ends the wait too, and the rules still in memory (marked old) are used. When the rules or the swaps could not be loaded, the page shows the recipe page's `FoodRulesNotice` (for the rules: "…so the list shows the ingredients without swaps.") with "Try again" and sums without swaps meanwhile; offline at the start the lines come without swaps, as on the recipe page.
- **A swapped line** has the new ingredient's shop section, staple flag and pack size, which `GET /api/v1/swaps` sends (`toSection`, `toIsStaple`, `toPack` of `CatalogueSwap`; older clients ignore them). A swapped staple goes under "You'll also need".
- **Not covered:** picking or changing a variation on the shopping page (change it on the recipe page and Add again), a variation stored with a week plan meal, food rule marks on the list, print and the [share page](share-links.md) (as written, on purpose), and notes in the exported text.

## Fast start

The list follows [Fast start](../fast-start.md):

1. Before the first render `ShoppingStore` is only resolved (by `AccountStore`, the shopping list button and the pages that inject it). Its constructor reads nothing from storage.
2. The shopping list button reads the count after its first render, behind `Task.Yield()`. The first read of the stored text is plain text with no JSON.
3. The shopping page loads its recipes after its first render, behind `Task.Yield()`, in parallel with one call each, and with them the food rules and the swaps when the list is not empty (kept in memory after the first load; not on the start path).
4. The sums need each line's section, staple flag and pack size, so `RecipeIngredientLine` carries `ShopSection`, `IsStaple` and `Pack`. They come with the existing `GET` call and add no request.

## Words and access

All text is in both resource files (`Shopping…` keys, and `ShopSection{Name}` for each `SupermarketSection`; a test checks each section has its key in both languages). The buttons and the stepper are real buttons with a visible keyboard focus and 44 px targets. The count on the shopping list button is not read twice: the button's label holds the number and the badge is hidden from a screen reader. The status lines on the recipe page and the notices on the shopping page are `role="status"`, and they stay in the page, visually hidden, while empty, so a screen reader announces the text that comes into them. A line's recipes open as a native `<details>`, so the keyboard and a screen reader work without script. The focus moves when the thing it was on leaves: after a moved staple to the staples heading (to "To buy" after the last one), after a removed recipe to the recipes heading (to the title after the last one), after Clear list to the title, and when the clipboard refuses to the text field, with its text selected.

Colours are palette variables ([Theme](theme.md)), so contrast holds in both themes. The count badge uses `--accent` with `--on-accent`. An axe-core run on the page passed in dark and light at 390 and 1280 px.

## Files

- `src/RSipe.Lib/Shopping/` (`ShoppingList`, `ShoppingPick`, `ShoppingSet`, `ShoppingText`, `ShoppingSum` with its records `ShoppingRecipe`, `ShoppingAmount`, `ShoppingPart`, `ShoppingPacks`, `ShoppingLine` and `ShoppingResult`, `ShoppingLineText`, `ShoppingVariation`), `src/RSipe.Lib/Swaps/` (`CatalogueSwap`, `SwapPick`, `RecipeSwaps`), `src/RSipe.Lib/Food/FitVariation.cs`, `src/RSipe.Lib/Recipes/RecipeIngredientLine.cs` (`ShopSection`, `IsStaple`, `Pack`), `src/RSipe.Lib/Recipes/PackSize.cs`, `src/RSipe.Lib/Recipes/ServingRules.cs`, `src/RSipe.Lib/Recipes/Scaling.cs`
- `src/RSipe.App/Recipes/RecipeMapping.cs` (`ToDetails` sends the section, staple flag and pack size), `src/RSipe.App/Swaps/SwapOrchestrator.cs` (the same three for a swap's new ingredient)
- `src/RSipe.Client/Services/ShoppingStore.cs`, `src/RSipe.Client/Components/RecipeText.cs` (`VariationAndSwaps`), `src/RSipe.Client/Components/FoodRulesNotice.razor`, `src/RSipe.Client/Services/AccountStore.cs` (`SignedOutAsync`), `src/RSipe.Client/Services/BrowserShare.cs` (`SendTextAsync`, `Select`), `src/RSipe.Client/wwwroot/js/app.js` (`rsipe.share.sendText`)
- `src/RSipe.Client/Pages/ShoppingPage.razor`, `src/RSipe.Client/Components/RecipeAddMenu.razor` (the "+" menu with the add row), `src/RSipe.Client/Pages/RecipePage.Actions.cs` (`AddToShopping`, the status line), `src/RSipe.Client/Layout/ShoppingButton.razor`, `src/RSipe.Client/Layout/MainLayout.razor`, `src/RSipe.Client/Components/LoadState.razor` (`FailedText`)
- `src/RSipe.Client/wwwroot/css/account-shopping-and-groups.css` (the `shopping-` classes, `.icon-badge` and the two-column top bar), `src/RSipe.Client/Resources/Strings.resx` and `Strings.nl.resx`, `FoodStrings.resx` and `FoodStrings.nl.resx` (`NoticeNotLoadedShopping`), `src/RSipe.Client/Program.cs`
- `tests/RSipe.Lib.Tests/Shopping/`, `tests/RSipe.App.Tests/ShoppingStoreTests.cs`, `tests/RSipe.App.Tests/ResourceFileTests.cs` (the section keys), `tests/RSipe.App.Tests/Support/FakeStorage.cs`, `tests/RSipe.App.Tests/SessionEndTests.cs`, `tests/RSipe.App.Tests/RecipeApiTests.cs`, `tests/RSipe.App.Tests/ShoppingRecipeTextTests.cs`, `tests/js/app-share.test.mjs`
