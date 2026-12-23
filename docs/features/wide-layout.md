# Wide layout

On a window of at least 840 px wide and 480 px tall (a tablet, an unfolded foldable, a browser on a PC) fourteen screens use the width: the recipe page puts the ingredients beside the steps, cooking mode puts the ingredients beside the current step, Home and Find show the recipe cards in a grid, the three admin pages (Ingredients, Swaps, People) put a side column beside a main column, and the account, groups, one group, food rules, settings, week plan and shopping list pages use two columns, a side column or a grid ([The other pages](#the-other-pages)). Below that size nothing changes, except the order of one block on the group page. The decisions are in [Wide layout](../decisions/20261218-wide-layout.md).

It is CSS in `css/wide-layout.css`, so it adds nothing to the start, and it follows the window live (resize, rotate, fold, unfold) without a reload. Small pieces of markup carry it: a class on the recipe page's top row, the wrappers around the recipe page's parts (`.recipe-body`, `.recipe-actions`, `.recipe-side`), a side column and two wrappers (`.cook-body`, `.cook-step`) in cooking mode's step screen, and two wrappers on each admin page. One page also needs a script: the admin Ingredients page moves its form out of its row, so it asks the window size ([Admin pages](#admin-pages)).

## When it applies

```mermaid
flowchart TD
    Window["Window size"] --> Wide{"At least 840 px wide<br/>and 480 px tall,<br/>on a screen?"}
    Wide -->|yes| Pages{"Which page?"}
    Wide -->|"no: a phone, a phone turned sideways,<br/>a portrait tablet, paper"| Phone["The phone layout, unchanged"]
    Pages -->|"recipe page, Home, Find, cooking mode,<br/>admin Ingredients, Swaps, People,<br/>account, groups, food rules, settings,<br/>week plan, shopping list"| Layout["Wide layout, up to 72rem (1152 px), centred"]
    Pages -->|"every other page"| Column["The 40rem (640 px) column"]
```

The rules sit in `@media screen and (min-width: 840px) and (min-height: 480px)`. `screen` keeps paper as it is ([Printing](printing.md)): `print.css` gives the recipe page's wrappers (`.recipe-body`, `.recipe-actions`, `.recipe-side`) `display: contents`, so the floats work as before. A window under 480 px tall, such as a phone in landscape, keeps the phone layout. A folded foldable gets the phone layout and an unfolded one gets what its size gets.

The pages that change are marked in markup: `.app-main:has(> .recipe-top)` (the recipe page's top row, also while the recipe loads, so the page does not jump when it arrives), `.app-main:has(> .recipes)` (Home and Find; the sign-in form on Home has no `.recipes`, so it keeps its column), `.app-main:has(> .admin-columns)`, also inside the [offline gate](connection.md#server-only-pages) while it shows its content (an admin page; only the admin's view renders it, so a member or a signed-out visitor keeps the column), and `.app-main:has(> .page-top.wide-page)` (the seven pages of [The other pages](#the-other-pages): their title row carries `wide-page` while a member is signed in, so the width is there from the first render and loading, a failed load, offline and an empty page keep it; a signed-out visitor has no mark and keeps the column). They get `max-width: 72rem`. The [timers bar](step-timers.md) lines up with them. The top bar keeps its contents, but on a window wider than 74rem (1184 px without a classic scrollbar) its logo and buttons keep to the same 72rem, one width on every page, with the phone's offsets: the logo at the column's left edge, the last button 8 px past its right edge. Below that width nothing changes. The update, install and "Not connected" banners keep their text and buttons to that width too; their coloured background stays the full width.

## Recipe page

```mermaid
block-beta
    columns 3
    head["Name, photo, description"]:3
    facts["Tiles (a third)"]:1 actions["Variation picker, Start (12rem, at the right)"]:2
    side["Pills, nutrition, notices, ingredients (a third, stays in view)"]:1 steps["Steps (two thirds)"]:2
```

- The head sits across the top. Under it one row holds the tiles (a third), the Variation picker and "Start" (about 12rem, at the right end); under that row the left column (the diet and allergen pills, the nutrition, the food rule notices, the ingredients) sits beside the steps, which start at the pills' height. The description keeps 48rem, and the tiles in the row fill their third, side by side.
- `.recipe-body` is the grid (1fr and 2fr, a column gap of 2.5rem, areas "facts actions" and "side steps"). The page order is tiles, Variation, Start, pills, nutrition, notices, ingredients, steps at every size, so the reading and Tab order is the screen order; on a phone this moves Variation and Start above the pills and the nutrition, and nothing else changes. A recipe with no steps keeps one column (the grid applies only with steps), and a recipe with no variations shows no Variation block, so the row holds the tiles and Start.
- `.recipe-actions` is a flex row on a wide screen: the picker at the left, Start at the right end, the "shown as" line under them (its `order` puts Start on the picker's row although the status line sits between them in the page). `.recipe-side` stretches to the row's height, so the sticky ingredients keep a tall containing block.
- The ingredients column is sticky (`top: 4rem`, below the row with Back, which also stays in view): it stays in view while the steps scroll. When the list is taller than the window it is `100dvh - 5rem` high and scrolls inside; while the timers bar shows, it is 145 px shorter, so the bar never covers its end. It is also shorter by the [error bar](client-errors.md)'s height while that bar shows.
- The loading shapes use the same wrappers (`RecipeLoading.razor`, `Loading.razor`), so the grid places them and the page does not jump when the recipe arrives; the tiles of the loading page sit in `.recipe-facts` there too.

## Cooking mode

```mermaid
block-beta
    columns 3
    top["Close, recipe name, Full screen, All steps, progress bar"]:3
    side["Ingredients with tick boxes (a third)"]:1 step["Step n of m, the step text, its timer (two thirds)"]:2
    space:1 nav["Back and Next"]:2
```

- Only the step screens have the side column: a `<section class="cook-side">` before the keyed screen (both in `.cook-body`, a grid), so it keeps its place and scroll from step to step while the step slides, with a heading "Ingredients" and the same `CookingIngredients` as the ingredients screen, so ticks, the diet and allergen row, food rules and swaps are the same (its section names are level 3, and the "not loaded" alert is left out, so a screen reader does not hear it on every step). It is `display: none` below the breakpoint, so a phone neither shows nor reads it. A tick made there is the tick of the ingredients screen.
- The column is as high as the free height of the screen and scrolls inside (`contain: size`), so a long list never pushes Back and Next out of the window.
- The step (heading, text, tips, timer) is wrapped in `.cook-step`, which is `display: contents` on a phone, so its layout is unchanged.
- `.cook` takes 72rem. The step text is 1.75rem, as on a phone. Lines in the side column are 44 px high (48 px on a phone).
- Back and Next sit under the step column. The ingredients screen and "All steps", and their row, stay a 40rem column in the middle.
- Swipe, the buttons, the timers bar and Full screen work as before; the swipe listener is still on `.cook`. The swipe hint's arrows show for 4 s on a device with touch and can sit over the ingredients column.
- The amount in cooking mode's ingredient lines keeps 0.5rem from the name also when its text is wider than the 4.5rem minimum (`.cook-lines .amount`, on every size).

## Home and Find

The recipe cards are a grid of at least 18rem a card (`repeat(auto-fill, minmax(18rem, 1fr))`, 3 across at 1152 px) with a gap of 0.75rem. The Pinned row, the line of buttons and the top row stay as they are. "Find recipes" is a button of 24rem in the middle under the grid. The loading shapes keep their phone layout.

## Admin pages

```mermaid
block-beta
    columns 3
    side["Side column (a third)"]:1 main["Main column (two thirds)"]:2
```

Each admin page has a side column and a main column inside `.admin-columns` (a grid of 1fr and 2fr, a gap of 2.5rem), in this order in the page, so the reading and Tab order is the screen order. Below the breakpoint `.admin-side` and `.admin-main` are plain blocks, so the page is the one column it was. The column marked `admin-sticky` stays in view (`top: 4rem`, below the row with Back) while the other scrolls; one taller than the window scrolls inside, and while the [timers bar](step-timers.md) or the [error bar](client-errors.md) shows it is shorter by that bar's height. The column has 0.5rem of padding, taken back by a negative margin, so a focus ring is not cut off. The pages differ in what goes where:

| Page | Side column | Main column |
|---|---|---|
| Ingredients (`/app/ingredients`) | Search, "Add ingredient", the list of rows | The form of the picked row, its remove question, or the add form; a hint when nothing is open. Sticky |
| Swaps (`/app/swaps`) | "Add a swap". Sticky | The groups. A swap's text and buttons are on one line; a swap with its edit fields or remove question open (`swap-open`) stacks as on a phone |
| People (`/app/people`) | "Invite someone" with its help text. Sticky | "Invited, not signed in yet" and "Members", the cards one or two across (`minmax(18rem, 1fr)`) |

### The Ingredients page

A narrow window opens the form in a [sheet](sheets.md). A wide one shows it in the main column, so one form shows at a time, and the list stays in view beside it. The page asks the window size through `WideScreen` (`Services/WideScreen.cs`), which gets it from `rsipe.wide` in `js/app.js`: a `matchMedia` with the query of `wide-layout.css`, answering the current value and each change. Nothing else in the app uses it, and the service reads the size when the page starts.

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
- The list is the page's own scroll; a list of 200 rows is long, so the Tab order goes through the list before the form. After Edit the focus is already in the form.

## The other pages

The account (`/account`), groups (`/account/groups`), one group (`/account/groups/{id}`), food rules (`/account/food-rules`), settings (`/settings`), week plan (`/week`) and shopping list (`/shopping`) pages go from the 40rem column to 72rem, marked `wide-page` on their `.page-top` while a member is signed in (see [When it applies](#when-it-applies)); a signed-out visitor keeps the 40rem column with the sign-in form. Below the breakpoint their wrappers are plain blocks, so the phone layout is unchanged; food rules' `.food-col` wrappers take no box (`display: contents`), because their parent is a flex column whose gap must reach the parts directly. The page-change animation skips the wrappers and moves their children, the same elements as before ([Motion](motion.md)).

| Page | Wide layout |
|---|---|
| Account | Two equal columns (`.page-halves`, a column gap of 2.5rem): the name card and the links left, the contributed variations, signing out, deleting and About right |
| Settings | Two equal columns: Look left, Language, Recipes and Notifications right; each column starts flush with its first heading |
| Food rules | The form itself is the grid (`.food-form.food-wide`): the diet and what to avoid left, the dislikes, sharing, the notes and Save right; the intro line stays above the columns, at most 40rem (`.wide-text`) |
| Groups | Two equal columns: "New group", the errors, the invitations and the groups left, "Check recipes against" right; the intro line stays above, at most 40rem |
| One group | Two equal columns: the name, the people, "Add people" and the others' rules left, the extra rules, Leave and Delete right. "Add people" stands right after the people on every size ([Groups](groups.md)) |
| Week plan | The seven day cards in a grid of at least 15rem a card (four across at 1152 px, three at 840 px), a gap of 0.75rem, the cards in a row equally high; the arrows with the dates and "Add these days to the shopping list" centred, at most 24rem; "For tomorrow" stays above the days |
| Shopping list | The recipes with Share, Copy, the status line and the text field in a side column (a third, `.shopping-side`) that scrolls with the page; "To buy", the staples and "Clear list" in the main column (two thirds, `.shopping-main`); the shop sections a grid of at least 18rem each (`.shopping-groups`), so opening a line moves only what is below it; the notices stay above both columns |

The reading and Tab order is the screen order: down the first column, then the second (the week plan's cards and the shop sections row by row), because the left column stands first in the page.

## Files

- `src/RSipe.Client/wwwroot/css/wide-layout.css`, `src/RSipe.Client/wwwroot/index.html` (the link), `src/RSipe.Client/wwwroot/css/print.css` (the recipe page's wrappers flat), `src/RSipe.Client/wwwroot/css/step-timers-and-cooking-mode.css` (`.cook-lines .amount`, `--timer-bar-max`)
- `src/RSipe.Client/wwwroot/css/app.css` (the top bar's and the banners' side padding on a window wider than 74rem (1184 px without a classic scrollbar)), `src/RSipe.App/wwwroot/css/share.css` (the shared page's header, which lines up with its own 40rem of text)
- `src/RSipe.Client/Pages/RecipePage.razor` (`.recipe-body`, `.recipe-actions`, `.recipe-side`), `src/RSipe.Client/Components/RecipeTopRow.razor` (`.recipe-top`), `src/RSipe.Client/Components/RecipeLoading.razor`, `Loading.razor` (the shapes in the same wrappers), `src/RSipe.Client/Pages/CookingPage.razor` (`.cook-body`, `.cook-side`, `.cook-step`), `src/RSipe.Client/Components/CookingIngredients.razor` (`InSideColumn`)
- The admin pages: `src/RSipe.Client/Pages/IngredientsPage.razor`, `SwapsPage.razor`, `People.razor` (`.admin-columns`), `src/RSipe.Client/Services/OpenForms.cs` (the open-forms rules of the Ingredients page), `src/RSipe.Client/Services/ListFocus.cs` (which row takes the focus after a remove, also on the group page), `src/RSipe.Client/Components/IngredientAdminRow.razor` (the form in the row or in the column), `IngredientAdminFields.razor` (`oninput`), `src/RSipe.Client/Services/WideScreen.cs`, `src/RSipe.Client/wwwroot/js/app.js` (`rsipe.wide`), `src/RSipe.Client/Resources/IngredientStrings*.resx` (`PanelHint`), `tests/js/app-wide.test.mjs`, `tests/RSipe.App.Tests/OpenFormsTests.cs`
- The other pages: `src/RSipe.Client/Pages/AccountPage.razor`, `GroupsPage.razor`, `GroupPage.razor`, `FoodRulesPage.razor`, `SettingsPage.razor`, `WeekPage.razor`, `ShoppingPage.razor` (the `wide-page` mark and the column wrappers), `src/RSipe.Client/wwwroot/css/motion.css` (the wrappers stay out of the page-change animation), `menus-and-settings.css` (the first heading of the page and of each column), `editor-fields-and-notices.css` (a standalone outline button inside a column keeps its margin), `tests/RSipe.App.Tests/WideLayoutMarkupTests.cs`
