# Navigation

Every page that goes back has the same back button at the top, with the page's title in the middle of the same row. "RSipe" in the top bar is a link to the start screen from every page. A page that is still loading shows grey shapes in the place of its content ([Loading](loading.md)). Requirements: the navigation feature's R1 to R7.

## The back button

A rounded outline button with a chevron and the word "Back" ("Terug" in Dutch), the same on every page. `BackLink` draws it, on every page in the table. Where it goes is in its accessible name, "Back to Recipes" ("Terug naar Recepten"), which starts with the visible word (WCAG 2.5.3); the cooking page's loading row, the editor and the contributed variation page name no target, so their name is plain "Back". The short button keeps the room of a top row on a small phone ([record 21](../decisions/20261210-navigation.md#21-what-do-the-back-buttons-say)). It is a link to a fixed address, not the browser's last page: a page opened from a link or after a restart has no page before it. When the entry before this one is that address, the click goes back to it, so the history does not grow ([History entries](#history-entries)).

```mermaid
block-beta
    columns 3
    back["‹ Back"] title["New recipe"] import["Import (new recipe) or bin (saved recipe)"]
    name["Name …"]:3
    count["Page 1 of 3"]:3
    next["Next"]:3
```

| Screen | Goes to (the target in the accessible name) | Title in the row |
|---|---|---|
| Editor page 1 (new or saved recipe) | the recipe, or the start screen for a recipe never saved | New recipe or Edit recipe, and at the end the Import button (new recipe) or the round bin button that deletes the recipe (saved recipe) |
| Editor page 2 | page 1 | Ingredients |
| Editor page 3 | page 2 | Steps |
| Delete account | Account | Delete your account? |
| Start times, Not found | Recipes (the start screen) | the page's title |
| Your account, Shopping list, Week plan | Recipes (the start screen) | the page's title |
| Food rules, Settings, People | Account | the page's title |
| About this version | Account, or Recipes when signed out | About this version |
| Import | New recipe | Import a recipe |
| Scan a box (`/app/scan`) | Import a recipe | Scan a box |
| A scanned box (`/app/products/{barcode}`) | Scan a box (the scan page) | the box's name, or "Scan a box" while it loads |
| Contributed variation | the recipe page, in that variation (with `?from=find` when the recipe was opened from the Find page) | the page's title |
| Find recipes | Recipes (the start screen) | Find recipes, and at the end the Filters and search buttons ([search](find.md)); the two buttons stay together, see "The title in the middle" below |
| Recipe page, opened from a card of the Find page (`?from=find`) | Find recipes (the Find page, as it was left) | none, as the recipe page below |
| Recipe page | Recipes (the start screen) | none: the title stays under the photo; the row keeps the round "+" button (a published recipe), Edit (author only) and the round More button; "+" opens Add to shopping list and Add to week plan ([recipe page](recipe-page.md#the-plus-menu)), More opens Share, Print and Pin ([recipe page](recipe-page.md#the-more-menu)). It fits one line at 320 px, also in Dutch for the author of a recipe opened from Find ([record 18](../decisions/20261210-navigation.md#18-where-do-add-to-shopping-list-and-add-to-week-plan-go-on-the-recipe-page), [record 21](../decisions/20261210-navigation.md#21-what-do-the-back-buttons-say)) |
| Cooking mode, while the recipe loads | the recipe page | none |

- **One component:** `src/RSipe.Client/Components/BackLink.razor` draws every button, so no page has a plain back link. It takes no label: the page passes only `Target`, the name of where it goes, and `BackLink` builds the accessible name from the `BackTo` text. `UiTextTests` fails when a page passes a label.
- **Look:** at least 44 px high, a 1 px edge in `--edge`, text in `--text`, no underline, and the keyboard focus ring of every link. The edge has at least 3:1 and the text at least 4.5:1 on `--bg` in both themes ([Theme](theme.md)).
- **The title in the middle:** a row that holds the back button and a title is three columns (`minmax(max-content, 1fr)`, the title, `minmax(max-content, 1fr)`), so the title is in the middle of the row (`.page-top:has(> .back-link + h1)` in `css/page-top-and-buttons.css`). The title's text is centred, and the side columns are equal, so a button at the end (Import, or the bin) keeps it in the middle of the page. Neither side is narrower than what it holds on one line: plain `1fr` columns left the Find page's two buttons 64 px in Dutch at 412 px, and they need 94 px (Edge, build before the fix, 17 Dec 2026). A title wider than the space between two equal sides moves away from the wider of the two side items, and wraps between its words only when it is wider than the space left beside them. It never goes under the button. With the short "‹ Back" button, a title sits at most 42 px off the middle at 360 to 412 px (Edge on Windows, 18 Dec 2026). A title beside a wider item at the end sits off the middle by the difference of the two sides: Find's title in Dutch sits 5 px left, because its two buttons (94 px) are wider than "‹ Terug" (83 px). Rows that do not hold a back button followed by a title (the recipe page, the cooking page while it loads, the start screen's title line) keep their own layout.
- **Below 22.5 rem (360 px):** the row is a wrapping flex row instead: the title is beside the button, to the left, takes the free space and wraps in it. A title whose longest word is wider than the space beside the button (Dutch "Boodschappenlijst" beside "‹ Terug") goes to the next line, rather than running out of the window. A centred title could not do this: a single long word does not wrap in its column, and a centred "Boodschappenlijst" in the three columns runs past the side padding below 332 px (Edge on Windows, 18 Dec 2026; a phone's font may differ by a few pixels). So below this width the title is not in the middle. At 320 px in Dutch, the Find page's title "Recepten zoeken" leaves no room for the buttons beside "‹ Terug": its two buttons stay side by side and sit under the row's first line (Edge, 18 Dec 2026). The Import page's Scan button wraps the same way.
- **Import** is at the end of the top row on page 1 of a new recipe only (`page-top-action`: the third column, or the right end of the flex row). On page 1 of a saved recipe the same place holds the round bin button ("Delete recipe", 44 px, in the danger colour), which opens a dialog: see [the editor](recipe-editor.md#the-editor). A Dutch "Recept bewerken" is one line from 390 px beside the bin, and two lines below that (measured with the real stylesheets, Edge, 13 Dec 2026). The editor's page count is not in the row: see [the editor](recipe-editor.md#the-editor).
- **Back on page 1** drops what was typed and not saved (`RecipeEditor.Close`). `BackLink` runs its `OnClick` before the link opens its address, and the [import](import.md) banner's close button puts the focus on it (`BackLink.FocusAsync`).
- **Not back buttons:** the "Close" ("Sluiten") buttons inside forms and questions (they close the form or the question and stay on the page, and a form's Close drops what was typed: [record 24](../decisions/20261210-navigation.md#24-what-does-the-button-that-closes-a-form-say); `UiTextTests.FormButtons_SayCloseAndNotBack`), the Cancel buttons inside other forms and dialogs, the "Cancel" button at the bottom of a contributed variation, "Keep my account", the cooking page's step "Back" and the recipe page's "Back to 4" (servings) are other controls, styled on their own.
- **"Recipe not found":** a page that fails to load shows its own back button at the top; `LoadState` has no extra "Back" link.

## The "RSipe" link

`Layout/AppTitle.razor` draws "RSipe" in the top bar as a link to the start screen (`href=""`, so `/app/`), with the app logo (28 px) on its left, inside the link, at the left of the top bar ([record 2 of App logo](../decisions/20261214-app-logo.md#2-where-does-the-logo-sit-in-the-top-bar)). The logo is decorative (`alt=""`), so the link's name stays "RSipe". It looks like a plain title: the accent colour, no underline, semibold. It is 44 px high and has the focus ring. On the start screen it has `aria-current="page"`. `index.html` has the same link in the static shell, so the header does not move when .NET takes over; a click before .NET starts loads `/app/`.

A recipe being edited stays held, as with the other top bar buttons: opening New recipe again shows what was typed. Only "Back" on page 1 drops it. The click adds no history entry: it goes back when the start screen is the entry before, else it replaces the current entry ([History entries](#history-entries)).

## History entries

A plain link or `NavigateTo` pushes a history entry. Left alone, the back button to Recipes from a recipe would leave the start screen, the recipe and the start screen again, and the phone's Back on the start screen would go to the recipe instead of leaving the app. So every back button, "RSipe" in the top bar, the empty shopping list's "Go to the recipes" button and the moves after sign-in, sign-out, deleting the account, deleting a recipe and an ended session on the Find page call `NavigationManager.BackOrTo` (`Services/NavigationHistory.cs`):

```mermaid
flowchart TD
    click["Back button, RSipe, sign-in, sign-out, delete"] --> before{"Is the entry before this one the target?"}
    before -->|yes| back["history.back()"]
    before -->|no| home{"Is the target the start screen?"}
    home -->|yes| replace["Replace this entry with the start screen"]
    home -->|no| push["Push the address, as a link does"]
```

- **The trail:** `js/app.js` wraps `history.pushState` and `replaceState`. Each entry the page pushes keeps the address of the entry before it in its state (`rsipePrevious`, next to Blazor's own fields), without a `#fragment`. The browser keeps the state across a reload, so the trail survives one. `rsipe.history.previous()` reads it, and is null for the first entry of a window and for an entry the script did not make. A replace keeps what the entry knows. In a browser tab, Back, a replace, then Forward leaves the old address in the entry ahead; the installed app has no Forward button. `tests/js/app-history.test.mjs` runs the trail in a fake browser.
- **No dead end:** a page opened with no entry before it (a link, a restart) and its back button to Recipes replace the page with the start screen, so Back there leaves the app.
- **Other entries:** the cooking page's own entries (`CookingHistory`) and the popup menus' entries (`PopupHistory`, [record 15](../decisions/20261210-navigation.md#15-what-does-the-phones-back-button-do-while-a-popup-menu-is-open)) push and pop entries at the same address. A popup menu that is removed while open (the page took it away with no move) takes its entry off again; after a move to another address nothing is taken off. A reload keeps an open menu's entry, but the menu is closed and Blazor has no state for it, so `js/app.js` takes it off with `history.back()` at its start, before .NET starts, when the entry's state is `popup-menu` (the same string as `PopupHistory.State`, each names the other): the first Back after the reload goes to the page before. The entry ahead stays: a browser tab's Forward onto it opens no menu. A choice run through `PopupMenuBase.PickAsync` must not move to another address at once: it does not wait for the Back that takes the entry off, and no such choice exists. The Make it popup's links and the Who's eating panel's "Your groups" button replace the menu's entry instead (`MakeItPill`, `GoButton` with `Replace`).
- **Modifier clicks:** a back button, "RSipe" and the empty shopping list's button have `@onclick:preventDefault`, so Ctrl+click or Shift+click on them runs the move in the same tab and opens no new tab or window. The long press menu of a link, with "Open in new tab", is off in the app already.
- **Checked (Zenfone 9, Android 14, Chrome 158, installed app, 17 Dec 2026):** start, a recipe, the back button to Recipes keeps `history.length` at 2, and Back closes the app, also after a reload of the recipe page.
- ⚠️ UNCERTAIN: on Roel's Pixel, Back on the start screen of the installed app shows a black, dead page before a second Back closes the app. The Zenfone does not show it, and no code reads or pushes an entry at the start. If it still shows, it is a check on the Pixel after the deploy (requires human review).

## No text links

An in-app move is a button or a card, never a link inside a sentence ([record 19](../decisions/20261210-navigation.md#19-are-there-text-links-in-the-app)). `Components/GoButton.razor` is an outline button, 44 px high, that calls `NavigationManager.NavigateTo` with an address. It replaces the text links that stood in or beside a line of text:

| Where | Button says | Goes to |
|---|---|---|
| The "Who's eating" panel, with no group | Your groups | the Groups page |
| The status line of "Add to shopping list" (recipe page) and of the week page's shopping button | Open the list | the shopping list |
| The status line of "Add to week plan", and the form's "Already planned" notice | Open the week plan | the week page, on the plan of the meal |
| An editor error on another page | the page's name | that page of the editor |
| About this version | Start times | the start times page |
| The bottom of the account page | About this version | the About page |

Left as they are: links to a page that look like a button or a card (`BackLink`, "RSipe", the cards of the account and Groups pages, the recipe cards), the recipe names in the shopping list and on the product page, the variation names under "Your variations" on the account page, the rows of the timer bar (the whole row is the target), the "Reload" link of the error banner in `index.html` (static HTML, before .NET runs), and the two links to outside sites (the recipe's source and the Open Food Facts credit, which open a new tab, [record 5 of Long press and links](../decisions/20261214-long-press.md#5-what-does-a-tap-on-the-recipes-source-link-do)). A new in-app move in a sentence uses `GoButton`.

## A page that is loading

`Components/Loading.razor` draws the shapes of a page that is loading, in the flow of the page, under the top row. `LoadState` (editor, recipe page, cooking mode, shopping list, contributed variation), `SignedOutNotice`, the start screen and the Food rules page use it, and the panels and sections that waited with a "Loading…" text use it with a smaller shape. It shows at once and has no delay. See [Loading](loading.md) and [record 1 of Loading](../decisions/20261215-loading.md#1-what-does-a-waiting-page-show).

## Status regions

A text that appears after the page has rendered (a failed load, "Scaled from 4 people", a result) is announced by a screen reader only when its `role="status"` region was in the page first (WCAG 4.1.3). So the region is always rendered and the `@if` sits inside it: `<div role="status">@if (failed) { <p>…</p> }</div>`. A region that renders in the same pass as the controls or text it belongs to, so it is in the page before its text changes, stays inside its `@if`: the import summary, the "needs an update" notice of a contributed variation and the summary of the variation picker. `UiTextTests.StatusRegion_NeverStartsInsideAnIf` reads the `.razor` files and fails on any other region inside an `@if` or `else if` block, or that is the only content of an `else` block (a loaded page's content), unless its text depends on a condition on the same line (`?`). So the flaw does not come back.

## Pull-to-refresh

The document scrolls, so a pull down from the top of a page makes Chrome on Android reload it. No page needs that to get fresh data (an update applies by itself and the retry banner reloads by itself, the lists load fresh), and a reload loses what is only in memory. So some pages block it ([record 14](../decisions/20261210-navigation.md#14-which-pages-block-pull-to-refresh)):

| Page | Pull-to-refresh | Why |
|---|---|---|
| Start screen, Find, recipe page, shopping list | kept | read pages: a pull shows the newest data |
| Account, Settings, About, Delete account, Start times, Not found | kept | nothing unsaved; picks save at once |
| People | blocked | the invite form is lost |
| Groups, one group | blocked | the new-group name, the rename and the add-people forms are in memory |
| Cooking mode | blocked | it covers the whole page (no top bar) and is swipe-driven; a pull while scrolling up a long step restarts the app |
| Editor (new, edit, ingredients, steps) | blocked | the unsaved typing is lost (`RecipeEditor` is memory only) |
| Contributed variation (new, edit) | blocked | the form is in memory |
| Import | blocked | the pasted text or photo is lost, and an AI call may run |
| Food rules | blocked | a half-filled form |
| Swaps (admin) | blocked | the add form and a swap being edited are in memory |
| Recipe page and week page, while a meal form is open | blocked | the typed days, people and servings are in memory |
| Any page while the sign-in form shows | blocked | the code step is lost, and a new code costs one of the 20 mails a day |

One rule in `css/step-timers-and-cooking-mode.css`, `html:has(.cook, .sign-in-form, .no-pull-refresh) { overscroll-behavior-y: contain; }`, with the class `no-pull-refresh` on the `.page-top` of the ten blocked pages (the editor has three of them) and on the meal form (`WeekMealForm`) while it is open. `contain` stops the refresh and keeps the overscroll glow. A new page keeps the browser's pull until it gets the class. The same classes keep an [automatic app update](app-updates.md) from reloading the page: a page with a form in memory needs the class for both. Chrome on Android takes the value from `html` (checked on a Zenfone 9 with a real pull, 2026-12-14).

## Files

- `src/RSipe.Client/Services/NavigationHistory.cs`, `src/RSipe.Client/Services/BrowserHistory.cs`, `src/RSipe.Client/wwwroot/js/app.js` (the history trail and the drop of a leftover popup menu entry at start), `tests/js/app-history.test.mjs`
- `src/RSipe.Client/Components/BackLink.razor`, `src/RSipe.Client/Components/GoButton.razor`, `src/RSipe.Client/Components/Loading.razor`, `src/RSipe.Client/Components/LoadState.razor`, `src/RSipe.Client/Components/SignedOutNotice.razor`
- `src/RSipe.Client/Components/PopupHistory.cs`, `src/RSipe.Client/Components/PopupMenuBase.cs`
- `src/RSipe.Client/Layout/AppTitle.razor`, `src/RSipe.Client/Layout/MainLayout.razor`, `src/RSipe.Client/wwwroot/index.html`
- `src/RSipe.Client/wwwroot/css/page-top-and-buttons.css` (`.back-link`, `.page-top`, `.page-top-action`, `.loading`), `src/RSipe.Client/wwwroot/css/app.css` (`.app-title`, `.app-mark`) and `src/RSipe.Client/wwwroot/css/step-timers-and-cooking-mode.css` (the pull-to-refresh rule next to `html:has(.cook)`)
- `src/RSipe.Client/Pages/About.razor`, `AccountPage.razor`, `ContributedVariationPage.razor`, `CookingPage.razor` (with `CookingPage.Loading.cs`), `DeleteAccount.razor`, `FindPage.razor`, `FoodRulesPage.razor`, `GroupPage.razor`, `GroupsPage.razor`, `ImportPage.razor`, `NotFound.razor`, `People.razor`, `RecipeList.razor`, `RecipePage.razor` (with `RecipePage.State.cs`, `.Variations.cs` and `.Actions.cs`), `SettingsPage.razor`, `ShoppingPage.razor`, `StartTimes.razor`, `SwapsPage.razor`, `WeekPage.razor`; `src/RSipe.Client/Scanning/ScanPage.razor` and `ProductPage.razor`
- `src/RSipe.Client/Pages/Editor/EditBasics.razor`, `EditIngredients.razor`, `EditSteps.razor`
- `tests/RSipe.App.Tests/ThemeTests.cs` (the contrast of the edge and the text), `tests/RSipe.App.Tests/UiTextTests.cs` (the status regions, the words of the back and form buttons)
