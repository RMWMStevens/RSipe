# Recipes

Members keep their recipes in RSipe: a name, a description, types, a yield, a source, ingredient lines that point to a shared ingredient catalogue, and steps in the author's order. The start screen lists the member's own recipes, the ones they pinned or added and those of the people in their [groups](groups.md), and a [Find page](find.md) lists the published recipes of everyone else. A recipe page scales the amounts to another yield. A three-page editor adds and changes recipes. A draft is seen only by its author; publishing shows it to every member. Every recipe call needs a signed-in member. While the [login](login.md) is off, the app says that sign-in is coming.

The editor, the data, the API, scaling and the variations have pages of their own: [Recipe editor](recipe-editor.md), [Recipe data](recipe-data.md), [Recipe API](recipe-api.md), [Scaling and amounts in steps](scaling.md) and [Variations](variations.md).

## What the user sees

### The start screen, `/app/`

```mermaid
block-beta
    columns 4
    space header["RSipe"]:2 account["List and account buttons"]
    title["Recipes"] search["(search icon)"] filters["(filters icon)"] people["(who's eating icon)"] new["+ New"]
    pinned["Pinned: (Thaise curry · 35 min) (Overnight oats · 10 min)"]:4
    sort["2 recipes"]:2 sortbutton["(sort icon) Newest"]:2
    card1["Chicken satay with rice · (clock) 40 min · Dinner"]:4
    card2["Lentil soup [Draft] · (clock) 45 min · Dinner"]:4
    find["(search icon) Find recipes"]:4
```

- "My recipes": the member's own recipes, published and drafts, every recipe the member pinned or [added](pins-and-views.md#added-recipes), whoever wrote it, and the published recipes of the people who share a [group](groups.md#the-lists) with the member (`by=home`). They show in the order the member picked in the sort button (newest first until they pick another), and the chips "All · Mine · Others" narrow them to the member's own recipes or to the others: see [Pins and views](pins-and-views.md). A card shows the name and a "Draft" badge for a draft. Its second line starts with a clock and the ready-in time, then the types, then the author, only for another member's recipe: the member's own recipes and drafts show no name, and another member's recipe shows in the Pinned row, or in the list when the author shares a group with the member or the member added it. A pinned recipe of another member shows its author in the Pinned row too. A recipe without a ready-in time starts with its types. A recipe that breaks the member's [food rules](food-rules.md) also gets a warning icon with "Breaks your food rules", or two arrows with "Fits with swaps" when every breaking line has a fitting [swap](swaps.md). An author who left shows as "former member". A recipe with a photo shows it as a 72 px square at the left of the card, see [Photos](photos.md).
- On the title's line, a search button and a Filters button narrow the list by words, type, ready-in time and ingredients: see [Search and filters](search.md). They cover only the recipes of this list. With no search the list is as above.
- "New" (accessible name "New recipe"; below 26 rem only its plus) sits on the title's line after the three round buttons at 360 px; at 320 px the buttons may wrap under the title. A recipe from a link or from pasted text starts with "Import" on the editor's first page: see [Recipe import](import.md).
- **Find recipes** is a full-width filled primary button with a search icon under the list, at least 48 px high. It links to the [Find page](find.md), which lists the published recipes of members who share no group with the member. It shows once the list is known: also when the list is empty, and during a search. A search text typed on the start screen goes along, and the Find page opens its search field with it.
- With no recipes of its own, the page says "No recipes of your own yet. Add one with the + button (New recipe), or find recipes from other people." Without a signed-in member it is the [sign-in form](accounts.md#the-app), or, while the login is off, it says "Sign-in is coming soon. Until then, recipes stay closed."

### A recipe, `/app/recipes/{id}`

```mermaid
block-beta
    columns 4
    space header["RSipe"]:2 account["List and account buttons"]
    back["‹ Recipes"]:1 plus["+"] edit["(pencil, author only)"] more["(three dots) More"]
    title["Chicken satay with rice"]:4
    badge["(globe) Satay Corner ↗"]:2 adapted["adapted by Test cook"]:2
    type["Type: Dinner"]:2 ready["Ready in: 40 min"]:2
    labels["(steak) Meat ⌄   (wheat) Gluten ⌄   (bean) Soybeans"]:4
    start["(play) Start"]:4
    serves["Serves"] minus["−"] amount["6"] plus2["+ people"]
    scaled["Scaled from 4 people. Back to 4"]:4
    line1["900 g"] name1["chicken thighs, in cubes"]:3
    section["For the sauce"]:4
    line2["1½"] name2["onions, finely chopped"]:3
    written["The amounts in brackets are for 6 people. The rest is written for 4 people."]:4
    prep["Prep"]:4
    step1["① Mix the chicken thighs (900 g)… (play) 15 min"]:4
    cook["Cook"]:4
    step3["③ Cook the rice. (play) 12 min"]:4
```

- **Back** says "Recipes" and goes to the start screen. A recipe opened from a card of the [Find page](find.md) has `?from=find` in its address, and its Back says "Find recipes" and goes to the Find page: see [Navigation](navigation.md#the-back-button).
- **Source:** a website or a product shows a badge with a generic icon (a globe or a box) and the site's name or the brand, and "adapted by" the author. With a link, the badge opens it in a new tab, with `rel="noopener noreferrer"`. RSipe stores no logo and fetches no favicon. An own recipe shows "By" the author.
- **Photos:** the dish photo under the title, and a product recipe's box photo next to the badge. Neither prints. See [Photos](photos.md).
- **Ingredients** in the author's order, with a heading where the section changes.
- **Steps** under "Prep" and "Cook" in the prep-first layout, or as one list. A step with a duration of 1 minute or more has a start button for a timer, see [Step timers](step-timers.md); a step with 0 minutes shows "· 0 min". Where a step names an ingredient for the first time, its amount stands right after the name, in brackets and bold: [Amounts in steps](scaling.md#amounts-in-steps). When some step counts as side work (chopping, marinating, preheating), two tabs above the steps, "All steps" and "Prep ahead", show all of them or only that work: [Prep ahead](prep-ahead.md).
- **Edit** is a round pencil button for the author only, named "Edit" or "Bewerken" (`aria-label` and `title`). It opens the editor. It sits right next to the More button, in `.page-actions` at the right end of the top row, and Back is alone at the left ([record 13](../decisions/20261210-navigation.md#13-where-does-the-edit-button-sit-on-the-recipe-page)). It has no text, so the top row (Back, "+", Edit, More) fits on one line at 320, 360 and 390 px, in English also with the Back text "Find recipes". The one exception is the author's own recipe opened from Find in Dutch at 320 px ("Recepten zoeken" is 164 px wide): `.page-actions` then wraps under Back as a group, the designed fallback of a narrow row. It is not printed.
- **"+"** is a round button with a plus at the right end of the top row, left of Edit and More, on a published recipe once it has loaded (a draft has none). While the recipe loads, a shape holds its place, as for More. It opens [the plus menu](#the-plus-menu), and it is not printed.
- **The pills** under the tiles (diet and allergens) that lead to a "Make it …" option are buttons with a chevron: see [Swaps](swaps.md#what-a-member-sees).
- **More** is a round button with three vertical dots at the right end of the top row, for every member, once the recipe has loaded. It opens a menu with Share, Print and Pin (or Unpin): see [The More menu](#the-more-menu). It is not printed.
- **Print** is a row of the More menu, for every member. It opens the browser's print dialog; the recipe prints without the app's chrome, see [Printing](printing.md). While the recipe is open, the page title is its name, so "Save as PDF" names the file after it; every other page is titled "RSipe".
- **Pin** is a row of the More menu, for every member, also on a draft. It pins the recipe to the member's start screen, or unpins it: see [Pins and views](pins-and-views.md). While the recipe is pinned, a small filled pin follows its name in the heading. It is not printed. Opening the page also counts a view there.
- **A draft** has a "Draft" badge after the name (0.5 rem from it, also after the pin mark) and the line "Only you see this draft. Publish shows it to everyone." under the title, with the same 0.5 rem gap as the other items of the head above and below it. It is not printed.
- **Share** is the first row of the More menu, for every member, on a published recipe only. It opens the panel that makes a read-only link to the recipe, see [Share links](share-links.md). It is not printed.
- **Diet and allergens:** a row under the tiles with one diet icon and word (Vegan, Vegetarian, Pescatarian, Meat), one chip per allergen, and a line naming the ingredients whose labels are not known. It follows the picked variation, is the same for every reader and is printed. See [Diet and allergen icons](diet-and-allergen-icons.md).
- **Food rules:** a member with food rules sees a collapsible warning block above the ingredients, a word and a strike-through on avoided lines and names in steps, and a quiet note on lines they don't like. The page opens a variation that fits the rules on its own. None of it is printed. See [Food rules](food-rules.md).
- **Start:** a wide button under the tiles, for a recipe with at least one step in the picked variation. It reads "Start" for every recipe, so it also fits a cake. It opens [Cooking mode](cooking-mode.md) at the servings picked on the page. It is not printed.
- **Scaling:** the stepper starts at the recipe's yield each time the page opens. A recipe in pieces counts [batches](scaling.md#batches). More in [Scaling](scaling.md#scaling).

### The plus menu

`Components/RecipeAddMenu.razor` is a second disclosure of the top row, built like the More menu on `PopupMenuBase` and the same popover and `.more-row` rows. It opens under the title line (`.add-menu`, anchored to the line, not to its button), so it stays on the screen at 320 px. Its rows are "Add to shopping list" and "Add to week plan", in that order; another row is one more button and one more callback.

- **Add to shopping list** puts the recipe on the [shopping list](shopping-list.md) at the servings shown (`RecipePage.Actions.cs`, `AddToShopping`). A status line under the top row (`role="status"`, always in the page) says what happened and links to the list. Adding again at the same servings says "Already on your shopping list for 4 people."; the list holds the recipe once. The count of the recipe is its servings, changed with the − and + of the list page.
- **Add to week plan** opens the meal form under the top row, with the focus on the cooking day ([Week plan](week-plan.md)). Its status line sits there too. After the form closes, the focus goes back to the "+" button.

### The More menu

```mermaid
block-beta
    columns 4
    back["‹ Recipes"]:2 edit["(pencil, author only)"] more["(⋮)"]
    space:2 menu["(share) Share · (printer) Print · (pin) Pin"]:2
```

`Components/RecipeMoreMenu.razor` is a disclosure: a button with `aria-expanded` and `aria-controls`, and a list of buttons under it. It is not an ARIA `menu`, so Tab moves through the rows and there are no arrow-key rules. It uses the sort menu's popover (`.popup-menu`, `.menu-backdrop`) and opening it runs no script call, so it is in the first render. The open, close, focus and Back code (below) is in `Components/PopupMenuBase.cs`, which this menu, the "+" menu, the Make it popup of a pill, the filters popover and the [sort menu](pins-and-views.md#what-the-user-sees) inherit; each menu only says which element gets the focus when it opens.

- **Rows**, in this order: Share (a published recipe only), Print, and Pin or Unpin. Each is at least 44 px high, with its icon and its word (`ShareButton`, `Print`, `Pin` or `Unpin`). Share opens the [share panel](share-links.md), Print the [print dialog](printing.md), and Pin pins or unpins ([Pins and views](pins-and-views.md)). The menu closes after a pick. The notices "Can't print…" and "Can't pin or unpin…" stay under the top row.
- **Focus:** Enter or Space on the button opens the menu and puts the focus on its first row. Escape, a tap outside it or a pick closes it and puts the focus back on the button; Tab away closes it. While the menu is open it has its own history entry at the same address (`PopupHistory`, as in [Pins and views](pins-and-views.md#what-the-user-sees)), so the phone's Back button closes it and stays on the recipe page, with the focus back on the button. Every other close takes that entry off again, so a closed menu leaves no extra entry. A pick moves the focus to the button before it starts the action, so the share panel, a native `<dialog>`, gives the focus back to a button that exists.
- **Pinned:** the pin row says "Unpin" with a filled pin while the recipe is pinned, and "Pin" with an empty one when not. The state also shows without the menu: a small filled pin in the accent colour follows the recipe's name in the heading, with the accessible text "Pinned" ("Vastgemaakt"), and it is not printed.

## The start screen and fast start

The start screen follows [Fast start](../fast-start.md):

1. Before its first render, `RecipeListStore.ReadCache` reads the list kept on the device, `rsipe.recipes` in `localStorage`, as plain text (`RecipeListText`: one record per recipe, fields split by ASCII separators; its version `v6` has the card photo's name, then when the recipe was listed, its views, when the member last opened it, when they pinned it, the recipe's language and the machine translation of its name (the card shows that name to a reader in the other language, see [Translations](translations.md)), and the dish photo's name and size, which the recipe page draws before the recipe arrives ([Loading](loading.md)), and a list saved with another version is read as no list: a `v3` copy held every recipe, so the app asks the API once). The copy holds the start screen's recipes only: the member's own, the ones they pinned or added and the published ones of their groupmates. The Find page keeps nothing on the device. The sort choice is kept in `rsipe.sort` and the "All · Mine · Others" pick in `rsipe.owner`, see [Pins and views](pins-and-views.md#sorting). No JSON, HTTP or `IJSRuntime`.
2. The first render shows the first 10 cards of that list (the Pinned row's cards count toward the 10), what a phone screen holds, or, when the last answer was 401, the sign-in form or "sign-in is coming" (from the member kept on the device, see [Accounts](accounts.md#the-app)). With all 30 cached recipes drawn at once, a cached start on a phone was 31 ms slower than the build before recipes; with 10 it was 5 ms slower, within the noise (median of 10 starts each, Zenfone 9, 8 Dec 2026).
3. After the first render, behind `Task.Yield()`, it draws the other cards, then fetches the list (`by=home`) and shows it. `data-list-state` on `.recipes` turns from `cached` to `fresh`.
4. It stores the fresh list for the next start. A 401 stores "signed out", and forgets the member kept on the device. When the fetch fails, the cached list stays, and the page tries again once the [retry banner](retry-banner.md)'s health check reaches the API.
5. After a fresh list it starts the sync of the [offline copies](offline-recipes.md): a full copy of each recipe on the list, and then its photos, for use without a connection. The recipe page reads the copy when its call fails; the service worker answers the photos from the kept files.

## Files

- `src/RSipe.Lib/Recipes/`, `src/RSipe.Lib/Ingredients/`, `src/RSipe.Lib/Text/TextNormalizer.cs`, `src/RSipe.Lib/RSipeJsonContext.cs`
- The sort, pins and views have their own files, listed in [Pins and views](pins-and-views.md#files).
- The share links have their own files, listed in [Share links](share-links.md#files).
- What a recipe's texts may not hold (links, email addresses, phone numbers) is in [Recipe API](recipe-api.md#links-contact-details-and-invisible-characters).
- The search and filters have their own files, listed in [Search and filters](search.md#files); the Find page's in [Find recipes](find.md#files).
- The photos have their own files, listed in [Photos](photos.md#files).
- The food rules have their own files, listed in [Food rules](food-rules.md#files).
- The recipe import's files are in [Recipe import](import.md#files) and [Recipe import: reading text](import-text.md#files).
- `src/RSipe.Client/Pages/RecipeList.razor`, `src/RSipe.Client/Pages/RecipePage.razor` (with `RecipePage.State.cs`, `.Variations.cs` and `.Actions.cs`), `src/RSipe.Client/Pages/Editor/`, `src/RSipe.Client/Components/` (`RecipeTopRow.razor`, `RecipeAddMenu.razor` is the "+" menu, `RecipeWeekAdd.razor`, `RecipeMoreMenu.razor` is the More menu, `PopupMenuBase.cs` its open, close and focus code, `PopupHistory.cs` gives an open menu its history entry)
- `src/RSipe.Client/Services/BrowserPrint.cs`, `src/RSipe.Client/Services/RecipeApi.cs`, `ApiOutcome.cs`, `ApiResult.cs`, `RecipeListStore.cs`, `RecipeEditor.cs`, `RecipeDraft.cs`, `LineDraft.cs`, `StepDraft.cs` and `MissingTab.cs` in `src/RSipe.Client/Services/`

- The editor has its own files, listed in [Recipe editor](recipe-editor.md#files); the data in [Recipe data](recipe-data.md#files) and the API in [Recipe API](recipe-api.md#files); the scaling in [Scaling and amounts in steps](scaling.md#files); the variations in [Variations](variations.md#files); the "Prep ahead" tabs in [Prep ahead](prep-ahead.md#files).
