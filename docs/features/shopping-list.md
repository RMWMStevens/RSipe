# Shopping list

A member picks recipes and the app adds up what to buy. "Add to shopping list" on a recipe puts it on the list at the servings shown, with the variation shown and the member's [swaps](swaps.md): the list sums the lines as the recipe page shows them. The shopping page, `/app/shopping`, shows the recipes and one list of lines, grouped by the part of the supermarket they are in. The list can be shared as text or copied.

The list lives on the device, in `localStorage`. It has no API of its own, no table and no migration. The page reads each picked recipe through the existing `GET` call, the member's food rules and the swaps through the calls the recipe page uses, and the [At home list](at-home.md) through `GET /api/v1/at-home`, whose items the sum takes off. For a recipe added for a week plan meal with [guests](guest-rules.md) it reads the meal through `GET /api/v1/week/meals/{id}`. The [store names](offers.md#the-shopping-lists-store-names) come from `POST /api/v1/offers/list`. How the amounts are added, the packs and the variations and swaps are in [Shopping list amounts](shopping-list-amounts.md).

On a wide window the recipes stand in a side column beside what to buy ([Wide layout](wide-layout.md#the-other-pages)).

## What the user sees

```mermaid
block-beta
    columns 4
    space header["RSipe"]:2 account["List (2) and account buttons"]
    back["‹ Back"] title["Shopping list"]:3
    athome["At home (centred)"]:4
    recipes["Recipes (2): name, − 6 people +, remove"]:4
    bystore["Group by store (with a store name on screen)"]:4
    export["Share list"]:2 copy["Copy list"]:2
    buy["To buy"]:4
    section["Vegetables and fruit"]:4
    line["3½ onions + 100 g, chevron (tap for the recipes)"]:4
    staples["You'll also need: salt (tap to put it on the list)"]:4
    clear["Clear list"]:4
```

- **On the recipe page**, "Add to shopping list" adds the recipe at the servings shown. On a phone it is a row of the [plus menu](recipe-page.md#the-plus-menu); a wide screen shows it as a [direct action button](recipe-page.md#direct-actions-on-a-wide-screen). A [short message](short-messages.md) says what happened, with an "Open" button: "On your shopping list for 4 people, Vegan, with swaps.", "Changed to 6 people, Vegan on your shopping list." (the recipe was there with other servings, another variation or another swaps state), "Already on your shopping list for 6 people." (same servings, variation and swaps state), or "Your shopping list holds 20 recipes already. Remove one first.", which stays in the page. The message names the variation shown, and "with swaps" when a swap was made. A draft has no Add action, except a new recipe that [only this device has](offline-drafts.md#a-new-recipe-on-the-device): it is the only action. The recipe is on the list once, whatever its variation: its count is its servings, changed with the stepper below ([record 9](../decisions/20261210-shopping-list.md#9-how-does-a-member-count-a-recipe-twice-on-the-shopping-list)), and an Add with another variation or swaps state replaces the first ([record 10](../decisions/20261210-shopping-list.md#10-what-does-a-second-add-do-when-the-cook-shows-another-variation-of-a-recipe-on-the-list)). See [Variations and swaps](shopping-list-amounts.md#variations-and-swaps) on the amounts page.
- **From the week plan**, the button "Add these days to the shopping list" puts each recipe cooked on the 7 days shown on the list, at its servings (a recipe cooked twice gets the sum) through `ShoppingStore.Set(recipeId, servings, shoppingDay)` ([Week plan](week-plan.md)). With shopping days set, it first asks for one trip or all days shown. A new recipe is added as the recipe opens; one on the list keeps its variation and swaps state.
- **The shopping list button** in the top bar, a bulleted-list icon, sits next to the account button while someone is signed in, and the [week plan](week-plan.md) button (a calendar icon) sits before it. With the [bottom bar](main-navigation.md) it is the Shopping tab. The "Add to shopping list" row draws the same icon. The button shows how many recipes are on the list, and nothing for an empty list. Its label names the number for a screen reader ("Shopping list, 2 recipes").
- **The recipes** have a servings stepper (− and +, from `RecipeRules.YieldMin` to `YieldMax`, 1 to 1000) and a remove button, which shows "{name} removed." with [Undo](short-messages.md#undo). The recipe name links to the recipe (`?from=shopping`, so its [back button returns here](back-and-quitting.md#a-recipes-way-back)), and a line under it names the variation and says "with swaps" when a swap was made ("Vegan, with swaps"). The stepper keeps the variation and the swaps state. A recipe in pieces counts [batches](scaling.md#batches) instead: the stepper goes ½, 1, 2, 3 …, shows "2 batches (50 pieces)", and its buttons say "Fewer batches for Test cookies". The message on the recipe page and the lines behind a tap name batches too ("Test cookies (2 batches): 500 g flour").
- **The lines** are in sections in the order of the supermarket (`SupermarketSection`), with "Other" last for an ingredient without a section. Inside a section they sort by the ingredient's name in the app's language (the singular, even when the line shows a plural). The section headings exist in the app only. A tap on a line, which has a chevron at its end, opens a list of the recipes behind it: "Pasta carbonara (6 people): 1½ onions", and for a line a variation or a swap put in place of another "Pasta carbonara (6 people): 100 g plant butter, instead of butter". Share and Copy stay plain ([record 12](../decisions/20261210-shopping-list.md#12-does-the-shopping-page-show-what-was-changed)).
- **Store names:** with offers on, a line of a main ingredient on offer at the member's stores ends in the store ("500 g chicken breast · Lidl"); opened, it also shows the product and prices, and the credit link stands under "To buy" ([The shopping list's store names](offers.md#the-shopping-lists-store-names)). The names come after the list, and never hold it up.
- **Share and copy with stores:** each line keeps its store name. The switch "Group by store", above the two buttons while a name shows, groups the text under the store names, with the other lines under "Any store"; the screen keeps its sections. The device remembers the switch (`rsipe.shopping.by-store`).
- **"You'll also need…"** holds the staples (salt, oil and the like: `IsStaple` in the catalogue). They are not on the list or in the exported text, as a cook has them. A tap on one moves it onto the list, in its section with its amount.
- **"You have at home"** holds the ingredients of the listed recipes that are on the [At home list](at-home.md), with their amount there. A tap puts the full amount on the list after all (the same moved ids as a staple); "Clear list" forgets that. Share and Copy hold only what is to buy.
- **The button "At home"** is centred above "Go to recipes" on an empty list and above the items on a non-empty list. It opens the [At home page](at-home.md), whose items this list leaves out.
- **Share list** opens the share sheet where the browser has one. **Copy list** puts the text on the clipboard. When the clipboard refuses, the text shows in a read-only field to copy by hand.
- **Clear list** asks "Clear the whole list?" first, with two full-width buttons one above the other, then empties the list, and the staples that were moved onto it are forgotten.
- An empty list shows an icon, how to add a recipe, the centred "At home" button and then "Go to the recipes" (`EmptyState`).

## What is kept on the device

The list is plain text in `localStorage` (`rsipe.shopping`, `ShoppingText`): a version (`v1`), then the moved staples as ingredient ids, then one record per recipe, separated by the control characters RS (U+001E) and US (U+001F), as `CookingText` does. A record has 2 fields (the recipe id and the servings) for a pick that reads "as the recipe opens" with the swaps on, which is every record made before variations were kept. Any other pick has 5: the id, the servings, the variation number (empty for "as the recipe opens"), the variation's name (an author's variation only) and `1` when the swaps are off, else `0`. A pick with a [shopping day](offers.md#the-shopping-lists-store-names) has a 6th field, the day as `yyyy-MM-dd`, after those 5. The servings are a whole number, or a half with a full stop (`12.5` for half a batch of 25). A damaged record is skipped and never takes the others along. No swap, swapped line or food rule of the member is kept: food rules stay in memory ([Food rules](food-rules.md)). The guests of a recipe are JSON in a key of their own, `rsipe.shopping-guests` ([Guest rules](guest-rules.md#privacy)).

- The list holds at most 20 recipes (`ShoppingList.Max`). The 21st is refused with a message.
- Adding a recipe that is on the list replaces its pick (`ShoppingList.Set(ShoppingPick)`); the stepper changes only the servings (`Set(recipeId, servings)`), and the week plan the servings and the shopping day. Removing the last recipe also puts the moved staples back.
- A moved staple stays on the list until "Clear list" or until the last recipe leaves it.
- Every end of a session forgets the list (`ShoppingStore.Clear`, called by `AccountStore.SignedOutAsync`, see [Accounts](accounts.md#the-app)): the list names recipes, and a recipe may be a draft.
- The list does not follow a recipe's changes. The page loads each recipe fresh when it opens, so it always sums what the recipe says now. A recipe that is gone, or is another member's draft again, drops off the list (the member's own drafts stay) with the notice "1 recipe was deleted or is a draft again: off the list." A 401 ends the session and forgets the list, as on every page. Any other failure keeps the list and shows "Can't load your shopping list right now." with "Try again". The page follows the account: while nobody is signed in, also when the session ends with the page open, it shows the sign-in notice (or "Sign-in is coming soon" where the login is off) instead of the list. When the API can't be reached, a recipe on the list is read from its [offline copy](offline-recipes.md#reading-a-copy), with the line "No connection: this is the copy kept on this device."; a recipe with no copy shows the failure for the whole list.

The list belongs to one window, as the [cooking places](cooking-mode-details.md#the-place-is-kept) do: a window writes the whole list at its next change.

## Translated recipes

The recipe name shows in the reader's language, as the recipe page shows it, and follows the choice made there ("Show original"). The ingredient names are the catalogue's, in the reader's language; a member-added ingredient has its other-language name from the translation sweep. See [Translations](translations.md).

## Fast start

The list follows [Fast start](../fast-start.md):

1. Before the first render `ShoppingStore` is only resolved (by `AccountStore`, the shopping list button and the pages that inject it). Its constructor reads nothing from storage.
2. The shopping list button reads the count after its first render, behind `Task.Yield()`. The first read of the stored text is plain text with no JSON.
3. The shopping page loads its recipes after its first render, behind `Task.Yield()`, in parallel with one call each, and with them the food rules and the swaps when the list is not empty (kept in memory after the first load; not on the start path).
4. The sums need each line's section, staple flag and pack size, so `RecipeIngredientLine` carries `ShopSection`, `IsStaple` and `Pack`. They come with the existing `GET` call and add no request.

## Words and access

All text is in both resource files (`Shopping…` keys, and `ShopSection{Name}` for each `SupermarketSection`; a test checks each section has its key in both languages). The buttons and the stepper are real buttons with a visible keyboard focus and 44 px targets. The count on the shopping list button is not read twice: the button's label holds the number and the badge is hidden from a screen reader. The [short messages](short-messages.md) and the notices on the shopping page are `role="status"`, and they stay in the page, visually hidden, while empty, so a screen reader announces the text that comes into them. The servings between − and + are a status too. A hidden status region says what a press did: "{staple} added." or "Shopping list cleared.". A line's recipes open as a native `<details>`, so the keyboard and a screen reader work without script. The focus moves when the thing it was on leaves: after a moved staple to the staples heading (to "To buy" after the last one), after a removed recipe to the recipes heading (to the title after the last one), after Clear list to the title, and when the clipboard refuses to the text field, with its text selected.

Colours are palette variables ([Looks and palettes](palettes.md)), so contrast holds in every palette. The count badge uses `--fill` with `--on-accent`. An axe-core run on the page passed in dark and light at 390 and 1280 px.

## Files

- `src/RSipe.Lib/Shopping/` (`ShoppingList`, `ShoppingPick`, `ShoppingSet`, `ShoppingText`), `src/RSipe.Lib/Swaps/` (`SwapPick`), `src/RSipe.Lib/Recipes/RecipeIngredientLine.cs` (`ShopSection`, `IsStaple`, `Pack`), `src/RSipe.Lib/Recipes/ServingRules.cs`, `src/RSipe.Lib/Recipes/Scaling.cs`
- `src/RSipe.App/Recipes/RecipeMapping.cs` (`ToDetails` sends the section, staple flag and pack size)
- `src/RSipe.Client/Services/ShoppingStore.cs`, `src/RSipe.Client/Components/RecipeText.cs` (`VariationAndSwaps`), `src/RSipe.Client/Components/FoodRulesNotice.razor`, `src/RSipe.Client/Services/AccountStore.cs` (`SignedOutAsync`), `src/RSipe.Client/Services/BrowserShare.cs` (`SendTextAsync`, `Select`), `src/RSipe.Client/wwwroot/js/app.js` (`rsipe.share.sendText`)
- `src/RSipe.Client/Pages/ShoppingPage.razor` and `ShoppingPage.Offers.cs`, `src/RSipe.Client/Services/GroupByStoreChoice.cs`, `src/RSipe.Client/Components/RecipeAddMenu.razor` (the "+" menu with the add row), `src/RSipe.Client/Pages/RecipePage.Actions.cs` (`AddToShopping`, the message), `src/RSipe.Client/Layout/ShoppingButton.razor`, `src/RSipe.Client/Layout/MainLayout.razor`, `src/RSipe.Client/Components/LoadState.razor` (`FailedText`), `src/RSipe.Client/Components/EmptyState.razor`
- `src/RSipe.Client/wwwroot/css/account-shopping-and-groups.css` (the `shopping-` classes, `.icon-badge` and the two-column top bar), `src/RSipe.Client/Resources/Strings.resx` and `Strings.nl.resx`, `FoodStrings.resx` and `FoodStrings.nl.resx` (`NoticeNotLoadedShopping`), `src/RSipe.Client/Program.cs`
- `tests/RSipe.Lib.Tests/Shopping/`, `tests/RSipe.App.Tests/ShoppingStoreTests.cs`, `tests/RSipe.App.Tests/ResourceFileTests.cs` (the section keys), `tests/RSipe.App.Tests/Support/FakeStorage.cs`, `tests/RSipe.App.Tests/SessionEndTests.cs`, `tests/RSipe.App.Tests/RecipeApiTests.cs`, `tests/RSipe.App.Tests/ShoppingRecipeTextTests.cs`, `tests/RSipe.App.Tests/AtHomeMarkupTests.cs`, `tests/js/app-share.test.mjs`
