# Wide layout

On a window of at least 840 px wide and 480 px tall (a tablet or PC) fifteen screens use the width; the sections below name them. Below that size these wide rules add nothing. The decisions are in [Wide layout](../decisions/20261218-wide-layout.md).

It is CSS in `css/wide-layout.css`, so it adds nothing to the start, and it follows the window live (resize, rotate) without a reload. Shared components carry the recipe rows, list sidebars and direct actions; wrappers carry the recipe page, cooking mode and admin pages. `WideScreen` starts after Home's first render, so the first render does no size measuring or extra JSON parse. The admin Ingredients page also uses that service to move its form out of its row ([Admin pages](#admin-pages)).

## When it applies

```mermaid
flowchart TD
    Window["Window size"] --> Wide{"At least 840 px wide<br/>and 480 px tall,<br/>on a screen?"}
    Wide -->|yes| Pages{"Which page?"}
    Wide -->|"no: a phone, a phone turned sideways,<br/>a portrait tablet, paper"| Phone["The phone layout, without these wide rules"]
    Pages -->|"the pages of the sections below"| Layout["Wide layout, up to 72rem (1152 px), centred"]
    Pages -->|"every other page"| Column["The 40rem (640 px) column"]
```

The rules sit in `@media screen and (min-width: 840px) and (min-height: 480px)`. `screen` keeps paper as it is ([Printing](printing.md)): `print.css` gives the recipe page's wrappers `display: contents`, so floats work as before.

The pages that change are marked in markup: `.app-main:has(> .recipe-top)` (the recipe page's top row, also while the recipe loads, so the page does not jump when it arrives), `.app-main:has(> .recipes)` (Home, Find and the offers page; the sign-in form on Home has no `.recipes`, so it keeps its column), `.app-main:has(> .admin-columns)`, also inside the [offline gate](connection.md#server-only-pages) while it shows its content (an admin page; only the admin's view renders it, so a member or a signed-out visitor keeps the column), and `.app-main:has(> .page-top.wide-page)` (the seven pages of [The other pages](#the-other-pages)). They get `max-width: 72rem`. The [timers bar](step-timers.md) lines up with them. The top bar keeps its contents, but on a window wider than 74rem (1184 px without a classic scrollbar) its logo and buttons keep to the same 72rem, one width on every page, with the phone's offsets: the logo at the column's left edge, the last button 8 px past its right edge. The update, install and "Not connected" banners keep their text and buttons to that width too; their coloured background stays the full width.

## Recipe page

```mermaid
block-beta
    columns 3
    head["Name and Rate"]:3
    details["Photo, source, description (two thirds)"]:2 actions["Start, Cooked and the direct actions (a third)"]:1
    facts["Tiles (a third)"]:1 variation["Variation picker (two thirds)"]:2
    side["Pills, nutrition, notices, ingredients (a third, stays in view)"]:1 steps["Steps (two thirds)"]:2
```

- `.recipe-title-row` puts Rate at the title's right; the base rule stacks it directly under the title below this breakpoint. `.recipe-head-columns` then puts the photo, source and description beside `.recipe-action-column`. The column holds Start, Cooked and the rows that the phone has in its Add and More menus, all with their words. Without a photo the details take the full width and the actions wrap in rows under the description.
- `.recipe-body` is the grid (1fr and 2fr, a column gap of 2.5rem, areas "facts actions" and "side steps"). The tiles fill their third. `.recipe-actions` holds the Variation picker and the "shown as" line; Start and Cooked stay in the head's action column. Without a Variation picker this row is hidden and the steps start beside the tiles. The left column holds the diet and allergen pills, nutrition, food rule notices and ingredients beside the steps. A recipe with no steps keeps one column.
- The DOM order is title, Rate, details, direct actions, tiles, Variation, pills, nutrition, notices, ingredients, steps. The phone keeps one copy of each control and moves Start and Cooked back to the tile row; CSS does not hide a second set of focusable controls.
- The ingredients column is sticky (`top: 4rem`, below the row with Back): it stays in view while the steps scroll. When the list is taller than the window it is `100dvh - 5rem` high and scrolls inside; while the timers bar shows, it is 145 px shorter. It is also shorter by the [error bar](client-errors.md)'s height while that bar shows.
- The loading shapes use the same wrappers (`RecipeLoading.razor`, `Loading.razor`), including the head's action column, so the grid places them and the page does not jump when the recipe arrives; the tiles of the loading page sit in `.recipe-facts` there too.

## Cooking mode

```mermaid
block-beta
    columns 3
    top["Close, recipe name, Full screen, All steps, progress bar"]:3
    side["Ingredients with tick boxes (a third)"]:1 step["Step n of m, the step text, its timer (two thirds)"]:2
    space:1 nav["Back and Next"]:2
```

- Only the step screens have the side column: a `<section class="cook-side">` before the keyed screen (both in `.cook-body`, a grid), so it keeps its place and scroll from step to step while the step slides, with a heading "Ingredients" and the same `CookingIngredients` as the ingredients screen, so ticks, the diet and allergen row, food rules and swaps are the same (its section names are level 3, and the "not loaded" alert is left out, so a screen reader does not hear it on every step). It is `display: none` below the breakpoint, so a phone neither shows nor reads it. A tick there is a tick on the ingredients screen.
- The column is as high as the free height of the screen and scrolls inside (`contain: size`), so a long list never pushes Back and Next out of the window.
- The step (heading, text, tips, timer) is wrapped in `.cook-step`, which is `display: contents` on a phone, so its layout is unchanged.
- `.cook` takes 72rem. The step text is 1.75rem, as on a phone. Lines in the side column are 44 px high (48 px on a phone).
- Back and Next sit under the step column. The ingredients screen and "All steps", and their row, stay a 40rem column in the middle.
- Swipe, the buttons, the timers bar and Full screen work as before; the swipe listener is still on `.cook`. The swipe hint's arrows show for 4 s on a device with touch and can sit over the ingredients column.
- The amount in cooking mode's ingredient lines keeps 0.5rem from the name also when its text is wider than the 4.5rem minimum.

## Home, Find and offers

These pages use a side column and a main column (`.recipe-layout`, `minmax(15rem, 19.5rem) minmax(0, 1fr)`, gap 2rem; the side column is 16rem up to 60rem wide). On Home `RecipeSearchSidebar` holds the search field ("Search your recipes", "Zoek in je recepten"), owner and sort controls ("Sort", "Sorteren"), Who's eating after the first render, `RecipeQuickFilters` and More filters. Find has the same sidebar without the owner and Who's eating controls, with "Search" ("Zoeken") and the same short sort label. Home's title row holds Offers, New recipe and Find recipes. Offers puts its store picks and Change in the side column. The main column holds the recipe rows and their loading shapes.

The rows are one list, not a card grid. Pinned comes first on Home, then the remaining groups in their existing order. Each row shows the photo, name and marks, rating, ready-in time, types and author, with no action buttons. Adjoining rows share a collapsed border and square internal corners. Import cards stay outside these row rules and keep their own list gap, card layout and actions. The owner control uses the short wide words "All", "Alle", "Others" and "Anderen"; the phone keeps "All", "Alles", "Others" and "Van anderen". Who's eating keeps the neutral button look on wide screens, also with a count badge.

The sidebar stays in view below the top bar. Its height leaves room for the timers and error bars, and it scrolls inside when its contents are taller. Below the breakpoint the pages render the phone controls instead of the sidebar, and the layout wrappers stay plain blocks, so the phone keeps its cards, filters, sheets and Pinned row. Print keeps the phone layout too. The loading shapes use the same sidebar and row wrappers; wide loading cards share the loaded rows' box geometry and separators at both wide widths, so the following row stays in place. On a wide first render with a cached list, CSS hides the phone list bar. The transient Pinned cards share the loaded rows' grid, details, food-rule marks and Ink item borders, including wrapping content, so those row parts keep their geometry when `WideScreen.Start` replaces them.

## Admin pages

```mermaid
block-beta
    columns 3
    side["Side column (a third)"]:1 main["Main column (two thirds)"]:2
```

Each admin page has a side column and a main column inside `.admin-columns` (a grid of 1fr and 2fr, a gap of 2.5rem), in page order, so the reading and Tab order is the screen order. Below the breakpoint `.admin-side` and `.admin-main` are plain blocks, so the page stays one column. The column marked `admin-sticky` stays in view (`top: 4rem`, below the row with Back) while the other scrolls; one taller than the window scrolls inside, and while the [timers bar](step-timers.md) or the [error bar](client-errors.md) shows it is shorter by that bar's height. The column has 0.5rem of padding, taken back by a negative margin, so a focus ring is not cut off. The pages differ in what goes where:

| Page | Side column | Main column |
|---|---|---|
| Ingredients (`/app/ingredients`) | Search, "Add ingredient", the list of rows | The form of the picked row, its remove question, or the add form; a hint when nothing is open. Sticky |
| Swaps (`/app/swaps`) | "Add a swap". Sticky | The groups. A swap's text and buttons are on one line; a swap with its edit fields or remove question open (`swap-open`) stacks as on a phone |
| People (`/app/people`) | "Invite someone" with its help text. Sticky | "Invited, not signed in yet" and "Members", the cards one or two across (`minmax(18rem, 1fr)`) |

### The Ingredients page

A narrow window opens the form in a [sheet](sheets.md). A wide one shows it in the main column, so one form shows at a time, and the list stays in view beside it. The page asks the window size through `WideScreen` (`Services/WideScreen.cs`), which gets it from `rsipe.wide` in `js/app.js`: a `matchMedia` with the query of `wide-layout.css`, answering the current value and each change. The recipe page and its action column use the same service. Home, Find, Offers, the recipe page and TypePicker start it after their first render; the admin Ingredients page starts it in `OnInitialized`.

```mermaid
flowchart TD
    Click["Edit on a row"] --> Row["The row opens its form (its own draft)"]
    Row --> Wide{"Wide window?"}
    Wide -->|no| InSheet["The row opens the form in a sheet"]
    Wide -->|yes| Panel["The row gives the form to the page's right column (SectionContent, one section for each row)"]
    Panel --> Mark["The row is marked: panel fill, accent edge, aria-current"]
    Panel --> Focus["The focus goes to the form's heading"]
    Resize["The window crosses 840 x 480"] --> Where["The form moves between a sheet and the column; the draft stays with the row"]
```

- The row keeps its state (the form or the question, the draft, the usage answer), so a form that moves keeps what was typed. The four name fields bind on every key (`oninput`), so a value not yet committed is in the draft when the field is replaced.
- The page keeps the forms that are open in `OpenForms` (`src/RSipe.Client/Services/OpenForms.cs`: a row's id, or -1 for the add form), in the order they were opened, and a form that closes (Close, a saved change, a removal, or because another form opened on a wide window) leaves the list. The active form is the last one still there. A row that is not the active one closes while the window is wide, and drops what was typed, as Close does, except while its save or remove call is running: it closes when the call ends, and a call that ends with a message takes the column back, so the message shows. Going wide with several forms open (possible on a phone) keeps the active one. A search keeps the rows whose form is open, so it does not drop what was typed. One exception: on a wide window, a row whose save or remove call is still running when another form opens leaves the list of open forms, so a search that does not match it can drop it. It comes back to the list only if the call ends with the form still open.
- **Focus on a wide window:** Edit and "Add ingredient" move the focus to the form's heading (`tabindex="-1"`, no outline), where the form is not open already: then they only move the focus and keep the draft. Save and Close move it back to that row's Edit button, and closing the add form to "Add ingredient". After a remove the focus falls to the page: the button that had it is gone. A save that ends after the admin went on to another form leaves the focus alone. On a phone the form is in a sheet, and the page moves the focus further ([Admin ingredients](admin-ingredients.md#focus-on-a-phone)).
- The picked row keeps its Edit button, and a faint fill; an accent edge marks it too, so the mark does not rest on a faint fill.
- The hint in the empty column shows through CSS: it hides when the column holds `.ingredient-edit` or `.remove-ask`.
- The list is the page's own scroll; a list of 200 rows is long, so the Tab order goes through the list before the form.

## The other pages

The account (`/account`), groups (`/account/groups`), one group (`/account/groups/{id}`), food rules (`/account/food-rules`), settings (`/settings`), week plan (`/week`) and shopping list (`/shopping`) pages go from the 40rem column to 72rem. Their `.page-top` carries `wide-page` while signed in, so the width holds from the first render through loading, offline and empty states; a signed-out visitor keeps the 40rem column. Below the breakpoint the wrappers are plain blocks; food rules' `.food-col` wrappers are `display: contents`. The page-change animation skips the wrappers ([Motion](motion.md)).

| Page | Wide layout |
|---|---|
| Account | Two equal columns (`.page-halves`, gap 2.5rem): name card, links left; contributed variations, signing out, deleting, About right |
| Settings | Two equal columns: Look left, Language, Recipes, Notifications and, for the admin, Admin right |
| Food rules | The form is the grid (`.food-wide`): diet, avoid left; dislikes, sharing, remember, notes, Save right; intro above at 40rem (`.wide-text`) |
| Groups | Two equal columns: New group, errors, invitations, groups left; Check recipes against right; intro above at 40rem |
| One group | Two equal columns: name, people, Add people, others' rules left; extra rules, Leave, Delete right. Add people right after the people on every size ([Groups](groups.md)) |
| Week plan | Day cards in a grid of at least 15rem (four across at 1152 px, three at 840 px), gap 0.75rem, equally high in a row; arrows and "Add these days to the shopping list" centred, at most 24rem; offer line and "For tomorrow" above; "Cooked" and "Eaten" have no icon, and "Eaten" has small text |
| Shopping list | Recipes with "Group by store", Share, Copy, status line, text field in a side column (a third, `.shopping-side`) that scrolls with the page; To buy, "You have at home", staples, Clear list in the main column (two thirds, `.shopping-main`); shop sections a grid of at least 18rem (`.shopping-groups`); centred At home before the notices and both columns |

The reading and Tab order is the screen order: down the first column, then the second (day cards and shop sections row by row).

## Files

- `src/RSipe.Client/wwwroot/css/wide-layout.css`, `src/RSipe.Client/wwwroot/index.html` (the link), `src/RSipe.Client/wwwroot/css/print.css`, `src/RSipe.Client/wwwroot/css/step-timers-and-cooking-mode.css`, `search-and-recipe-page.css`
- `src/RSipe.Client/wwwroot/css/app.css` (the top bar and banners on a window wider than 74rem), `src/RSipe.App/wwwroot/css/share.css`
- `src/RSipe.Client/Pages/RecipePage.razor`, `RecipeList.razor`, `FindPage.razor`, `OffersPage.razor`, `src/RSipe.Client/Components/RecipeCardList.razor`, `RecipeCardMarks.razor`, `RecipeTopRow.razor`, `RecipeSearchSidebar.razor`, `RecipeSearchField.razor`, `RecipeSortMenu.razor`, `EatingButton.razor`, `RecipeQuickFilters.razor`, `RecipeActionRow.cs`, `RecipeActionRowFactory.cs`, `RecipeActionRows.razor`, `RecipeActionColumn.razor`, `RecipeCookActions.razor`, `RecipeLoading.razor`, `Loading.razor`, `src/RSipe.Client/Pages/CookingPage.razor`, `src/RSipe.Client/Components/CookingIngredients.razor`
- The wide words are in `src/RSipe.Client/Resources/Strings.resx`, `Strings.nl.resx`, `OffersStrings.resx` and `OffersStrings.nl.resx`
- The admin pages: `src/RSipe.Client/Pages/IngredientsPage.razor`, `SwapsPage.razor`, `People.razor`, `src/RSipe.Client/Services/OpenForms.cs`, `ListFocus.cs`, `src/RSipe.Client/Components/IngredientAdminRow.razor`, `IngredientAdminFields.razor`, `src/RSipe.Client/Services/WideScreen.cs`, `src/RSipe.Client/wwwroot/js/app.js`, `src/RSipe.Client/Resources/IngredientStrings*.resx`, `tests/js/app-wide.test.mjs`, `tests/RSipe.App.Tests/OpenFormsTests.cs`
- The other pages: `src/RSipe.Client/Pages/AccountPage.razor`, `GroupsPage.razor`, `GroupPage.razor`, `FoodRulesPage.razor`, `SettingsPage.razor`, `WeekPage.razor`, `ShoppingPage.razor`, `src/RSipe.Client/wwwroot/css/motion.css`, `menus-and-settings.css`, `editor-fields-and-notices.css`, `account-shopping-and-groups.css`, `tests/RSipe.App.Tests/WideLayoutMarkupTests.cs`
