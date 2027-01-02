# Navigation

Every page that goes back has the same back button at the top, with the page's title in the same row. "RSipe" in the top bar is a link to the start screen from every page. A page that is still loading shows grey shapes in the place of its content ([Loading](loading.md)). Requirements: the navigation feature's R1 to R7.

On a phone, a signed-in member has the bottom bar by default, and the top bar is away: see [Main navigation](main-navigation.md). This page describes the top bar's layout and what both layouts share. The row with the back button stays in view while the page scrolls, in both. The table below describes the phone: on a wide screen the recipe row keeps Back only and writes out its actions beside the photo, Find moves Filters and search to its sidebar, and the editor's Delete recipe shows its word.

## The back button

A rounded button with a soft fill, a chevron and the word "Back" ("Terug" in Dutch), the same on every page. With the bottom bar it is an arrow alone, without the fill. `BackLink` draws it, on every page in the table. Where it goes is in its accessible name, "Back to Recipes" ("Terug naar Recepten"), which starts with the visible word (WCAG 2.5.3); the cooking page's loading row, the editor and the contributed variation page name no target, so their name is plain "Back". The short button keeps the room of a top row on a small phone ([record 17](../decisions/20261210-navigation.md#17-what-do-the-back-buttons-say)). It is a link to a fixed address, not the browser's last page: a page opened from a link or after a restart has no page before it. When the entry before this one is that address, the click goes back to it, so the history does not grow ([History entries](history-after-a-save.md#history-entries)). With `AnyQuery`, the comparison uses the same address while ignoring its query.

```mermaid
block-beta
    columns 3
    back["‹ Back"] title["New recipe"] import["Import (new recipe) or bin (saved recipe)"]
    name["Name …"]:3
    count["Progress bar: 1 of 3"]:3
    next["Next"]:3
```

| Screen | Goes to (the target in the accessible name) | Title in the row |
|---|---|---|
| Editor page 1 (new or saved recipe) | the recipe, or the start screen for a recipe never saved; for an unsaved [copy](copy-a-recipe.md), the original | New recipe or Edit recipe, and at the end the Import button (new recipe) or the round bin button that deletes the recipe (saved recipe) |
| Editor page 2 | page 1 | Ingredients |
| Editor page 3 | page 2 | Steps |
| [History](recipe-history.md) | the recipe | History |
| A version in the history | History | none: the version's name is under the row |
| Delete account | Account | Delete your account? |
| Start times | Recipes (the start screen) | the page's title |
| Not found | Recipes (the start screen) | none: the title is under the row, with an icon and a "Go to the recipes" button |
| Your account, Shopping list, Week plan, a finished import that opens | Recipes (the start screen) | the page's title |
| [At home](at-home.md) (`/app/week/at-home`) | Week plan | the page's title |
| Food rules, Settings, People, Groups, Swaps (admin), Ingredients (admin) | Account | the page's title |
| One group | Groups | the group's name |
| About this version | Account, or Recipes when signed out | About this version |
| Import | New recipe | Import |
| Scan a product (`/app/scan`) | Import | Scan a product |
| A scanned box (`/app/products/{barcode}`) | Scan a product (the scan page) | the box's name, or "Scan a product" while it loads |
| Contributed variation | the recipe page, in that variation (with the `from` query of the recipe page when it has one) | the page's title |
| Find recipes | Recipes (the start screen) | Find recipes, and at the end the Filters and search buttons ([search](find.md)); the two buttons stay together, see "The title in the middle" below |
| Recipe page, opened from a card of the Find page (`?from=find`) | Find recipes (the Find page, as it was left) | none, as the recipe page below |
| Recipe page, opened from [At home](at-home.md) (`?from=at-home`) | At home | none, as the recipe page below |
| Recipe page, opened from the [week plan](week-plan.md) (`?from=week`) or the [shopping list](shopping-list.md) (`?from=shopping`) | Week plan, or Shopping list | none, as the recipe page below |
| The offers page | Recipes (the start screen) | the page's title |
| Recipe page, opened from a card of the offers page (`?from=offers`) | the offers page | none, as the recipe page below |
| [Statistics](statistics.md) | the offers page | the page's title |
| Recipe page, opened from a row of the Statistics page (`?from=statistics`) | the Statistics page | none, as the recipe page below |
| Recipe page | Recipes (the start screen) | none: the title stays under the photo; the row keeps the round "+" button (a published recipe), Edit (author and admin) and the round More button; "+" opens the rows that add something, such as Add to shopping list ([recipe page](recipe-page.md#the-plus-menu)), More opens Share, Print, Pin, History (for the author and the admin, with the switch on), Translation (for the author and the admin) and Delete recipe (for the admin) ([recipe page](recipe-page.md#the-more-menu)). It fits one line at 320 px, also in Dutch for the author of a recipe opened from Find ([record 15](../decisions/20261210-navigation.md#15-where-do-add-to-shopping-list-and-add-to-week-plan-go-on-the-recipe-page), [record 17](../decisions/20261210-navigation.md#17-what-do-the-back-buttons-say)) |
| Cooking mode, while the recipe loads | the recipe page | none |
| Recipe page, opened from "Used in" on the [Ingredients page](admin-ingredients.md) (`?from=ingredients`) | Ingredients | none, as the recipe page above |

- **One component:** `src/RSipe.Client/Components/BackLink.razor` draws every button, so no page has a plain back link. It takes no label: the page passes only `Target`, the name of where it goes, and `BackLink` builds the accessible name from the `BackTo` text. `UiTextTests` fails when a page passes a label.
- **Look:** at least 44 px high, a fill of `--soft` without an edge (forced colours show one), text in `--on-soft`, no underline, and the keyboard focus ring of every link. The contrast is in [Looks and palettes](palettes.md). On paper it has an outline instead ([Printing](printing.md)).
- **The title in the middle** (with the top bar; with the bottom bar it is at the left): a row that holds the back button and a title is three columns (`minmax(max-content, 1fr)`, the title, `minmax(max-content, 1fr)`), so the title is in the middle of the row (`.page-top:has(> .back-link + h1)` in `css/page-top-and-buttons.css`). The title's text is centred, and the side columns are equal, so a button at the end (Import, or the bin) keeps it in the middle of the page. Neither side is narrower than what it holds on one line: plain `1fr` columns left the Find page's two buttons 64 px in Dutch at 412 px, and they need 94 px (Edge, 17 Dec 2026). A title wider than the space between two equal sides moves away from the wider of the two side items, and wraps between its words only when it is wider than the space left beside them. It never goes under the button. With the short "‹ Back" button, a title sits at most 42 px off the middle at 360 to 412 px (Edge on Windows, 18 Dec 2026). A title beside a wider item at the end sits off the middle by the difference of the two sides: Find's title in Dutch sits 5 px left, because its two buttons (94 px) are wider than "‹ Terug" (83 px). Rows that do not hold a back button followed by a title (the recipe page, the cooking page while it loads, the start screen's title line) keep their own layout.
- **Below 22.5 rem (360 px):** the row is a wrapping flex row instead: the title is beside the button, to the left, takes the free space and wraps in it. A title whose longest word is wider than the space beside the button (Dutch "Boodschappenlijst" beside "‹ Terug") goes to the next line, rather than running out of the window. A centred title could not do this: a single long word does not wrap in its column, and a centred "Boodschappenlijst" in the three columns runs past the side padding below 332 px (Edge on Windows, 18 Dec 2026; a phone's font may differ by a few pixels). So below this width the title is not in the middle. At 320 px in Dutch, a long title leaves no room for the buttons beside "‹ Terug": they sit under the row's first line (Edge, 18 Dec 2026, with the old title "Recepten zoeken"). The Dutch Find title is "Zoeken" (`FindTitle`, [record 19](../decisions/20261210-navigation.md#19-how-does-the-find-title-fit-at-320-px-in-dutch)) so the row can fit; ⚠️ not measured. The Import page's Scan button wraps the same way.
- **Import** is at the end of the top row on page 1 of a new recipe only (`page-top-action`: the third column, or the right end of the flex row). On page 1 of a saved recipe the same place holds the round bin button ("Delete recipe", 44 px, in the danger colour), which opens a dialog: see [the editor](recipe-editor.md#the-editor). A Dutch "Recept bewerken" is one line from 390 px beside the bin, and two lines below that (measured with the real stylesheets, Edge, 13 Dec 2026). The editor's progress bar is not in the row: see [the editor](recipe-editor.md#the-editor).
- **Back on page 1** drops what was typed and not saved (`RecipeEditor.Close`). `BackLink` runs its `OnClick` before the link opens its address, and the [import](import.md) banner's close button puts the focus on it (`BackLink.FocusAsync`).
- **Not back buttons:** the "Close" ("Sluiten") buttons inside forms, inside questions that do not delete or remove anything, and at the bottom of a contributed variation (they close the form or the question and drop what was typed; in a form with a Save, Close is at the left and Save at the right end, except in the questions and the stacked buttons of the contributed variation: [record 4 of Buttons and focus](../decisions/20261213-buttons-and-focus.md#4-what-does-the-button-that-closes-a-form-say)); the safe button of each of the 10 questions that delete or remove something, which says "Keep it" ("Bewaren"; [record 6 of Buttons and focus](../decisions/20261213-buttons-and-focus.md#6-what-does-the-safe-button-of-a-delete-or-remove-question-say); the Share dialog's "Stop sharing" ends a link and keeps "Close"); "Keep my account", the cooking page's step "Back" and the recipe page's "Back to 4" (servings) are other controls, styled on their own.
- **A recipe that is not found:** the page shows its own back button at the top; `LoadState` has no extra "Back" link. Under it are an icon, "This recipe does not exist, or it is someone else's draft." and a "Go to the recipes" button (`EmptyState`). Another failed load shows a line and "Try again"; a 401 shows the signed-out notice and a 403 a line only.

## The "RSipe" link

`Layout/AppTitle.razor` draws "RSipe" in the top bar as a link to the start screen (`href=""`, so `/app/`), with the app logo (28 px) on its left, inside the link, at the left of the top bar's contents (on a window wider than 74rem (1184 px without a classic scrollbar), at the left edge of the wide pages' 72rem column, see [Wide layout](wide-layout.md); [record 2 of App logo](../decisions/20261214-app-logo.md#2-where-does-the-logo-sit-in-the-top-bar)). The logo is decorative (`alt=""`), so the link's name stays "RSipe". It looks like a plain title: blue (`--brand`), no underline, bold. It is 44 px high and has the focus ring. On the start screen it has `aria-current="page"`. `index.html` has the same link in the static shell, so the header does not move when .NET takes over; a click before .NET starts loads `/app/`.

A recipe being edited stays held, as with the other top bar buttons: opening New recipe again shows what was typed. Only "Back" on page 1 drops it, and going back to the original from a [copy](copy-a-recipe.md) nobody changed. The click adds no history entry: it goes back to the start screen under the page, else it replaces the current entry ([History entries](history-after-a-save.md#history-entries)).

## History entries

A back button, "RSipe" and the bottom bar's Recipes tab add no entry, and a tab or top bar button starts again from the start screen ([Back and quitting](back-and-quitting.md)). How the way back works, and what a save takes out of the history, is in [History](history-after-a-save.md#history-entries).

## No text links

An in-app move is a button or a card, never a link inside a sentence ([record 3 of Buttons and focus](../decisions/20261213-buttons-and-focus.md#3-are-there-text-links-in-the-app)). `Components/GoButton.razor` is a soft button, 44 px high, that calls `NavigationManager.NavigateTo` with an address. It replaces the text links that stood in or beside a line of text:

| Where | Button says | Goes to |
|---|---|---|
| The "Who's eating" sheet, with no group | Your groups | the Groups page |
| The full shopping list (recipe page) and the week page's "Not added" line | Open the list | the shopping list |
| The week form's "Already planned" notice, off the week page | Open the week plan | the week page, on the plan of the meal |
| An editor error on another page | the page's name | that page of the editor |
| About this version | Start times | the start times page |
| The bottom of the account page | About this version | the About page |

Left as they are: links to a page that look like a button or a card (`BackLink`, "RSipe", the rows of the account page, the cards of the Groups page, the recipe cards), the recipe names in the shopping list, the week plan and on the product page, the variation names under "Your variations" on the account page, the rows of the timer bar (the whole row is the target), the links to outside sites (the recipe's source, the Open Food Facts credit and the licence of the nutrition data, which open a new tab, [record 5 of Long press and links](../decisions/20261214-long-press.md#5-what-does-a-tap-on-the-recipes-source-link-do)), and "Licenses and sources" on About, a server page outside the app that opens in a new tab ([Licence notices](licence-notices.md)). A new in-app move in a sentence uses `GoButton`. The "Open" of a [short message](short-messages.md) is its own button.

The links that stand apart from a text (a meal's and the shopping list's recipe name, a timer row's name, a `.link-button`) show in the accent colour without a line. In light Ink the accent is the text colour, so there they are underlined ([record 7 of App style](../decisions/20261222-app-style.md#7-how-many-small-audit-points-go-in)). The credit link of the week plan's offer line and of the shopping list (`.offer-source`) stays in the muted colour, without an underline in any theme ([Offers](offers.md#the-week-plans-line-r19-r20)).

## A page that is loading

`Components/Loading.razor` draws the shapes of a page that is loading, in the flow of the page, under the top row. `LoadState` (editor, recipe page, cooking mode, shopping list, week plan, contributed variation), `SignedOutNotice` and other pages, such as the start screen, use it, and the panels and sections that waited with a "Loading…" text use it with a smaller shape. It shows at once and has no delay. See [Loading](loading.md) and [record 1 of Loading](../decisions/20261215-loading.md#1-what-does-a-waiting-page-show).

## Status regions

A text that appears after the page has rendered (a failed load, "6 people, scaled from 4 people", a result) is announced by a screen reader only when its `role="status"` region was in the page first (WCAG 4.1.3). So the region is always rendered and the `@if` sits inside it: `<div role="status">@if (failed) { <p>…</p> }</div>`. A region that renders in the same pass as the controls or text it belongs to, so it is in the page before its text changes, stays inside its `@if`: the import summary and the summary of the variation picker. The "needs an update" notice of a contributed variation works the other way: a hidden status paragraph above the page body is always in the page and carries the text, and the visible notice inside its `@if` has no live role and an aria-hidden paragraph (`WarningNotice`'s `AnnouncedElsewhere`), so a screen reader reads the sentence once. `UiTextTests.StatusRegion_NeverStartsInsideAnIf` reads the `.razor` files and fails on any other region inside an `@if` or `else if` block, or that is the only content of an `else` block (a loaded page's content), unless its text depends on a condition on the same line (`?`). It does not see a region inside another element of the block: check that by hand. The guard also watches `WarningNotice`: its `Alert` parameter puts a live role (`alert` or `status`) on the notice's paragraph, so a `<WarningNotice` usage with an `Alert` attribute inside an `@if` fails the same way, unless the usage is declared in `DeclaredLiveRoleNoticesInsideAnIf` in `tests/RSipe.App.Tests/UiTextTests.cs`. That list lives next to the guard and names each declared usage with the reason it may stay inside its `@if`.

## Pull-to-refresh

Which pages block a pull down from the top (it reloads the page in Chrome on Android) is on the [App updates](app-updates.md#pull-to-refresh) page: the same class stops an automatic update.

## Files

- The history code and its tests are in [History](history-after-a-save.md#files)
- `src/RSipe.Client/Components/BackLink.razor`, `src/RSipe.Client/Components/GoButton.razor`, `src/RSipe.Client/Components/RecipeTopRow.razor`, `src/RSipe.Client/Components/Loading.razor`, `src/RSipe.Client/Components/LoadState.razor`, `src/RSipe.Client/Components/SignedOutNotice.razor`, `src/RSipe.Client/Components/EmptyState.razor`
- `src/RSipe.Client/Layout/AppTitle.razor`, `src/RSipe.Client/Layout/MainLayout.razor`, `src/RSipe.Client/wwwroot/index.html`
- `src/RSipe.Client/wwwroot/css/page-top-and-buttons.css` (`.back-link`, `.page-top`, `.page-top-action`, `.loading`), `src/RSipe.Client/wwwroot/css/app.css` (`.app-title`, `.app-mark`), `src/RSipe.Client/wwwroot/css/navigation.css` (the row that stays in view) and `src/RSipe.Client/wwwroot/css/step-timers-and-cooking-mode.css` (the pull-to-refresh rule next to `html:has(.cook)`)
- `src/RSipe.Client/Pages/About.razor`, `AccountPage.razor`, `ContributedVariationPage.razor`, `CookingPage.razor` (with `CookingPage.Loading.cs`), `DeleteAccount.razor`, `FindPage.razor`, `FoodRulesPage.razor`, `GroupPage.razor`, `GroupsPage.razor`, `ImportJobPage.razor`, `ImportPage.razor`, `IngredientsPage.razor`, `NotFound.razor`, `People.razor`, `RecipeHistoryPage.razor`, `RecipeList.razor`, `RecipePage.razor` (with `RecipePage.State.cs`, `.Variations.cs` and `.Actions.cs`), `RecipeVersionPage.razor`, `SettingsPage.razor`, `ShoppingPage.razor`, `StartTimes.razor`, `SwapsPage.razor`, `WeekPage.razor`; `src/RSipe.Client/Scanning/ScanPage.razor` and `ProductPage.razor`
- `src/RSipe.Client/Pages/Editor/EditBasics.razor`, `EditIngredients.razor`, `EditSteps.razor`
- `tests/RSipe.App.Tests/ThemeTests.cs` (the contrast of the edge and the text), `tests/RSipe.App.Tests/UiTextTests.cs` (the status regions, the words of the back and form buttons)
