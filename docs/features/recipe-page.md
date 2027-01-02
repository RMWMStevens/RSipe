# Recipe page

A recipe opens at `/app/recipes/{id}`: its tiles, ingredients and steps, scaled to the servings picked on the page. Its top row holds Back on a wide screen, and Back with the round "+", Edit and More buttons on a phone. The start screen that lists the recipes is on [Recipes](recipes.md). On a window of 840 x 480 px or more the page is up to 72rem wide. The photo sits beside the title and description; the recipe's direct actions sit beside the photo, or in rows when there is no photo. The pills, nutrition and ingredients sit beside the steps ([Wide layout](wide-layout.md)). The rest of this page describes the phone layout and the shared reading order.

## Direct actions on a wide screen

On a window of 840 x 480 px or more, `RecipeActionColumn` writes out the actions beside the photo and description. Start and Cooked come first, then Add to shopping list, Add to week plan, Add a note when the member has none, and, on another member's recipe, Add to my recipes or Remove from my recipes, Add a variation and Make my own version. Edit follows for the author and admin. Share, Print, Pin or Unpin, History, Translation and Delete recipe follow when their usual conditions hold. Without a photo, the same actions wrap in rows under the description.

`RecipeActionRowFactory` builds these rows and the phone's Add and More menus from one action model, so their conditions, words, links and callbacks stay the same. A direct wide link pushes a history entry; a phone menu link replaces the menu's own entry. The page renders one `RecipeCookActions` instance and moves it between the phone's tile row and the wide column. It does not render CSS-hidden duplicate controls. The actions keep their phone behaviour, offline reasons and focus return; the week form returns focus to its wide Add to week plan row.

## What the page shows

Below is the phone layout.

```mermaid
block-beta
    columns 4
    space header["RSipe"]:2 account["List and account buttons"]
    back["‹ Back"]:1 plus["+"] edit["(pencil, author, admin)"] more["(three dots) More"]
    title["Chicken satay with rice"]:4
    rate["(star) Rate"]:4
    badge["(globe) Satay Corner ↗"]:2 adapted["adapted by Test cook"]:2
    type["Type: Dinner"]:2 ready["Ready in: 40 min"]:2
    variation["Variation: (•) Original   ( ) Vegan"]:4
    start["(play) Start   (check) Cooked"]:4
    labels["(steak) Not vegetarian ⌄   (wheat) Gluten ⌄   (bean) Soybeans"]:4
    nutrition["Nutrition per person · about 540 kcal ⌄"]:4
    serves["Serves"] minus["−"] amount["6"] plus2["+ people"]
    scaled["6 people, scaled from 4 people. Back to 4"]:4
    line1["900 g"] name1["chicken thighs, in cubes"]:3
    section["For the sauce"]:4
    line2["1½"] name2["onions, finely chopped"]:3
    written["The amounts in brackets are for 6 people. The rest is written for 4 people."]:4
    prep["Prep"]:4
    step1["① Mix the chicken thighs (900 g)… (play) 15 min"]:4
    cook["Cook"]:4
    step3["③ Cook the rice. (play) 12 min"]:4
```

- **Back** says "Back" (accessible name "Back to Recipes") and goes to the start screen. A recipe opened from a card of the [Find page](find.md) has `?from=find` in its address, and its Back (accessible name "Back to Find recipes") goes to the Find page: see [Navigation](navigation.md#the-back-button). One opened from the [offers page](offers.md) has `?from=offers`, goes Back there, and shows the offer block below. One opened from [At home](at-home.md) has `?from=at-home` and goes Back there. One opened from the [Statistics page](statistics.md) has `?from=statistics` and goes Back there. One opened from "Used in" on the [Ingredients page](admin-ingredients.md) has `?from=ingredients` and goes Back there. One opened from the [week plan](week-plan.md) has `?from=week`, and from the [shopping list](shopping-list.md) `?from=shopping`, and goes Back there ([Back and quitting](back-and-quitting.md#a-recipes-way-back)).
- **The offer block** ("On offer", "Acties") shows only on a recipe opened from the offers page, above the ingredients: per main ingredient on offer the store and product name, the price, "normally €…", the deal ("2 for €3.50", "with Lidl Plus") and the last day, with the credit link and the note to check the price in the store. While the offers load it says so, on a failure it says they could not be loaded, and when the feature is off there is no block. It is not printed ([Printing](printing.md)). See [Offers](offers.md).
- **Tiles:** the type and "Ready in", under the title. A recipe with a [season](seasons.md) also has a tile "Season" ("Seasons" with more than one), after "Ready in", and one with a style or spice level a tile "Style" ("Stijl") or "Spice" ("Pittigheid") after it, in that order. The cards don't show them. Roel's choice is [record 2 of Recipe tags](../decisions/20261224-recipe-tags.md#2-where-do-the-style-and-spice-tags-show).
- **Source:** a website or a product shows a badge with a generic icon (a globe or a box) and the site's name or the brand, and "adapted by" the author. With a link, the badge opens it in a new tab, with `rel="noopener noreferrer"`. RSipe stores no logo and fetches no favicon. An own recipe shows "By" the author.
- **Based on:** a [copy](copy-a-recipe.md) shows "Based on {name} by {author}" under the source line, as a pill that opens the original. It is printed as text.
- **The rating line:** directly under the title on a narrow screen and at its right on a wide screen (`.recipe-title-row`): a star, the average and the count, or "Rate"; a tap opens the [ratings](ratings.md) sheet. Not on a draft or paper.
- **Personal notes:** under the description, the member's own [note](personal-notes.md) and those of the people in their groups.
- **Photos:** the dish photo under the title, and a product recipe's box photo next to the badge. Neither prints. See [Photos](photos.md).
- **Ingredients** in the author's order, with a heading where the section changes.
- **Steps** under "Prep" and "Cook" in the prep-first layout, or as one list. A screen reader hears "Step 2:" before a step's text. A step with a duration of 1 minute or more has a start button for a timer, see [Step timers](step-timers.md); a step with 0 minutes shows "· 0 min". Where a step names an ingredient for the first time, its amount stands right after the name, in brackets and bold: [Amounts in steps](scaling.md#amounts-in-steps). When some step counts as side work (chopping, marinating, preheating), two tabs above the steps, "All steps" and "Prep ahead", show all of them or only that work: [Prep ahead](prep-ahead.md).
- **Edit** is a round pencil button on a phone, and a written-out row in the wide action column, for the author and for the admin on another member's published recipe (the recipe keeps its author), named "Edit" or "Bewerken". It opens the editor. On a phone it sits right next to the More button, in `.page-actions` at the right end of the top row, and Back is alone at the left ([record 11](../decisions/20261210-navigation.md#11-where-does-the-edit-button-sit-on-the-recipe-page); [record 22](../decisions/20261218-wide-layout.md#22-are-the-recipe-actions-written-out-on-a-wide-screen), in part). The phone's icon-only top row (Back, "+", Edit, More) fits on one line at 320, 360 and 390 px, in English and Dutch. Where a narrow row still does not fit, `.page-actions` wraps under Back as a group, the designed fallback. It is not printed.
- **"+"** is a round button with a plus at the right end of the phone's top row, left of Edit and More, on a published recipe once it has loaded (a draft has none, except a new recipe that [only this device has](offline-drafts.md#a-new-recipe-on-the-device), for the shopping list). While the recipe loads, a shape holds its place, as for More. It opens [the plus menu](#the-plus-menu). A wide screen writes out these rows in the action column instead. It is not printed.
- **Nutrition** sits right under the diet and allergen row: one folded line "Nutrition per person · about 540 kcal" that opens to protein, carbohydrate and fat and what was not counted; an (i) button beside the values opens the note and the source ([Nutrition](nutrition.md)). It follows the picked variation and swaps, not the servings, and it prints open.
- **The pills** under Start (diet and allergens) that lead to a "Make it …" option are buttons with a chevron: see [Swaps](swaps.md#what-a-member-sees).
- **The top row stays in view** while the page scrolls. With the [bottom bar](main-navigation.md#the-bar-at-the-top) it is the bar at the top, and it shows the recipe's name once the large title has scrolled under it.
- **More** is a round button with three vertical dots at the right end of the phone's top row, for every member, once the recipe has loaded. It opens a menu with Share, Print, Pin (or Unpin), History (for the author and the admin, with the switch on), Translation (for the author and the admin) and Delete recipe (for the admin): see [The More menu](#the-more-menu). A wide screen writes out these rows in the action column instead. It is not printed.
- **Print** is a row of the More menu, for every member. It opens the browser's print dialog; the recipe prints without the app's chrome, see [Printing](printing.md). The row prints the recipe as written; the browser's own print (Ctrl+P) keeps the [swaps](swaps.md) on screen ([Printing](printing.md#what-the-member-sees)). While the recipe is open, the page title is its name, so "Save as PDF" names the file after it; every other page is [named after itself](focus-and-long-press.md#the-pages-title-and-the-tabs-name).
- **Pin** is a row of the More menu, for every member, also on a draft. It pins the recipe to the member's start screen, or unpins it: see [Pins and views](pins-and-views.md). While the recipe is pinned, a small filled pin follows its name in the heading. It is not printed. Opening the page also counts a view there.
- **A draft** has a "Draft" badge after the name (a space apart, also after the pin mark) and the line "Only you see this draft. Publish shows it to everyone." under the title, with the same 0.5 rem gap as the other items of the head above and below it. It is not printed.
- **A save that is not sent** shows as a "Not sent yet" badge, with the reason when the server refused it ([Offline drafts](offline-drafts.md#a-save)).
- **Share** is the first row of the More menu, for every member, on a published recipe only. It opens the panel that makes a read-only link to the recipe, see [Share links](share-links.md). It is not printed.
- **Diet and allergens:** a row under Start with one diet icon and word (Vegan, Vegetarian, Pescatarian, Not vegetarian), one chip per allergen, and a line naming the ingredients whose labels are not known. It follows the picked variation, is the same for every reader and is printed. See [Diet and allergen icons](diet-and-allergen-icons.md).
- **Food rules:** a member with food rules sees a collapsible warning block above the ingredients, a word and a strike-through on avoided lines and names in steps, and a quiet note on lines they don't like. The page opens a variation that fits the rules on its own. The block, the words and the strikes are not printed. See [Food rules](food-rules.md). Opened from a card while a guest filter is on, or from a meal with guests, the page checks those [guest rules](guest-rules.md) too.
- **Start:** a wide button under the tiles and the Variation picker (when the recipe has one) on a phone, and the first action in the wide head's action column, for a recipe with at least one step in the picked variation. It reads "Start" for every recipe, so it also fits a cake. It opens [Cooking mode](cooking-mode.md) at the servings picked on the page. It is not printed.
- **Cooked:** beside Start on a phone and after Start in the wide action column, also on a recipe without steps, and not on a recipe that is only on this device. It opens the sheet that marks the recipe as cooked: who ate, and on which day of the last 7. See [Cooked meals](cooked-meals.md). It is not printed.
- **Scaling:** the stepper starts at the recipe's yield each time the page opens. A recipe in pieces counts [batches](scaling.md#batches). More in [Scaling](scaling.md#scaling).

## The admin's note

Under the description (after the translation notice) a member sees "The admin replaced X with Y in this recipe.", once, when the admin [replaced an ingredient](admin-ingredients.md#the-note-for-the-author) in the member's recipe or variation. "OK" closes it for good, "Change" opens the editor's ingredients page or the variation's page. It is not printed and not shown when the page has a copy only because the API did not answer (`ReplacedNotice`). OK clears the note in the kept offline copy too.

## The plus menu

`Components/RecipeAddMenu.razor` is a second disclosure of the top row, built like the More menu on `PopupMenuBase` and the same popover and `.more-row` rows. It and the More menu open under the title line (`.page-top:has(.more)` in `css/page-top-and-buttons.css`, anchored to the line, not to their buttons), so they stay on the screen at 320 px. Its rows are "Add to shopping list", "Add to week plan", "Add a note" (while the member has [none](personal-notes.md)) and, on a recipe of another member only, "Add to my recipes", "Add a variation" and "Make my own version", in that order; another row is one more button and one more callback, and a row that opens another page is a link, as in the Make it popup.

- **Add to shopping list** puts the recipe on the [shopping list](shopping-list.md) at the servings shown (`RecipePage.Actions.cs`, `AddToShopping`). A [short message](short-messages.md) says what happened, with "Open" for the list; a full list says so under the top row. The message names the variation shown, and "with swaps" when a swap was made ("On your shopping list for 4 people, Vegan, with swaps."). Adding again like this says "Already on your shopping list for 4 people."; the list holds the recipe once, and an Add with another variation or swaps state replaces the first. The list keeps the variation and whether the swaps were on ([Variations and swaps](shopping-list-amounts.md#variations-and-swaps)). The count of the recipe is its servings, changed with the − and + of the list page.
- **Add to week plan** opens the meal form in a [sheet](sheets.md) ([Week plan](week-plan.md)). What it added shows as a [short message](short-messages.md). After the form closes, the focus goes back to the "+" button.
- **Add a note** opens the form under the description: see [Personal notes](personal-notes.md). It needs a connection.
- **Add to my recipes** (or "Remove from my recipes" while the recipe is added) puts the recipe of another member on the member's own recipes, or takes it off: see [Added recipes](added-recipes.md#in-the-app). The row changes at once. When the API took the tap, a [short message](short-messages.md) says "Added to your recipes." or "Removed from your recipes."; a failed call puts the row back and shows a warning line instead.
- **Add a variation** (a published recipe of another member only) is a link to `recipes/{id}/variations/new`, keeping the page's `from` query: see [Contributed variations](contributed-variations.md#the-app). Like the Make it links it replaces the menu's own history entry, so Back from the editor comes back to the recipe.
- **Make my own version** (a published recipe of another member only) opens the editor with this recipe filled in, after a dialog about its variations when it has any: see [Copy a recipe](copy-a-recipe.md). It works without a connection.

## The More menu

```mermaid
block-beta
    columns 4
    back["‹ Back"]:2 edit["(pencil, author, admin)"] more["(⋮)"]
    space:2 menu["(share) Share · (printer) Print · (pin) Pin · (clock) History and (language) Translation, author and admin · (bin) Delete recipe, admin only"]:2
```

`Components/RecipeMoreMenu.razor` is a disclosure: a button with `aria-expanded` and `aria-controls`, and a list of rows under it (buttons, and links for History and Translation). It is not an ARIA `menu`, so Tab moves through the rows and there are no arrow-key rules. It is a popover (`.popup-menu`, `.menu-backdrop`) and opening it runs no script call, so it is in the first render. The open, close, focus and Back code (below) is in `Components/PopupMenuBase.cs`, which this menu, the "+" menu, the Make it popup of a pill, and the filters, Who's eating and [sort](pins-and-views.md#what-the-user-sees) [sheets](sheets.md) inherit; each popup menu only says which element gets the focus when it opens, and a sheet sets its own.

- **Delete recipe** shows for the admin on every published recipe ([record 21 of Access and accounts](../decisions/20261206-access-and-accounts.md#21-may-the-admin-delete-another-members-recipe)), in the danger colour. It asks the same question as the author's bin in the [editor](recipe-editor.md#the-editor) (`DeleteRecipeDialog`), then deletes the recipe, drops what the device keeps of it (`DeletedRecipes`) and goes where the back button goes. A failed delete shows under the top row (`Pages/RecipePage.Delete.cs`).
- **Rows**, in this order: Share (a published recipe only), Print, Pin or Unpin, History (the author's recipe, or for the admin a published one, with the switch on in Settings), Translation (the author or the admin, when the recipe has a translation into the language it is not written in) and Delete recipe. Each is at least 44 px high, with its icon and its word (`ShareButton`, `Print`, `Pin` or `Unpin`, `History`, `TranslationTitle`, `DeleteRecipe`). Share opens the [share panel](share-links.md), Print the [print dialog](printing.md), Translation the [correction page](translation-corrections.md), Pin pins or unpins ([Pins and views](pins-and-views.md)), and History is a link to the [older versions](recipe-history.md). After a restore there, a [short message](short-messages.md) says which version is back. The menu closes after a pick. The notices "Can't print…" and "Can't pin or unpin…" stay under the top row.
- **Focus:** Enter or Space on the button opens the menu and puts the focus on its first row. Escape, a tap outside it or a pick closes it and puts the focus back on the button; Tab away closes it. While the menu is open it has its own history entry at the same address (`PopupHistory`, as in [Pins and views](pins-and-views.md#what-the-user-sees)), so the phone's Back button closes it and stays on the recipe page, with the focus back on the button. Every other close takes that entry off again, so a closed menu leaves no extra entry. A pick moves the focus to the button before it starts the action, so the share panel, a native `<dialog>`, gives the focus back to a button that exists.
- **Pinned:** the pin row says "Unpin" with a filled pin while the recipe is pinned, and "Pin" with an empty one when not. The state also shows without the menu: a small filled pin in the accent colour follows the recipe's name in the heading, with the accessible text "Pinned" ("Vastgemaakt"), and it is not printed.

## Files

- `src/RSipe.Client/Pages/RecipePage.razor` (with `RecipePage.State.cs`, `.Variations.cs`, `.Actions.cs` and `.Delete.cs`, with `Components/DeleteRecipeDialog.razor` and `Services/DeletedRecipes.cs`)
- `src/RSipe.Client/Components/` (`RecipeTopRow.razor`, `RecipeAddMenu.razor` is the phone's "+" menu, `RecipeWeekAdd.razor`, `RecipeMoreMenu.razor` is the phone's More menu, `RecipeActionRow.cs`, `RecipeActionRowFactory.cs`, `RecipeActionRows.razor`, `RecipeActionColumn.razor` and `RecipeCookActions.razor` share the rows and Start/Cooked with the wide column, `PopupMenuBase.cs` its open, close and focus code, `PopupHistory.cs` gives an open menu its history entry)
- `src/RSipe.Client/Services/BrowserPrint.cs`, `src/RSipe.Client/Components/NutritionBlock.razor` ([Nutrition](nutrition.md))
