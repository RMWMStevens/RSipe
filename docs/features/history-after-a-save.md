# History

A move inside the app adds no needless history entry, and Back after a save, an import or a saved variation leaves the page that was just finished. The back button itself is on the [Navigation](navigation.md#the-back-button) page.

## History entries

A plain link or `NavigateTo` pushes a history entry. Left alone, the back button to Recipes from a recipe would leave the start screen, the recipe and the start screen again, and the phone's Back on the start screen would go to the recipe instead of leaving the app. So every back button (the History page's calls [`BackOrToAnyQuery`](#a-restored-version) instead), "RSipe" in the top bar, the Recipes tab of the [bottom bar](main-navigation.md#the-bottom-bar), the empty shopping list's "Go to the recipes" button, the "History" button of a [version that is gone](recipe-history.md#reading-and-restoring) and the moves after sign-in, sign-out, deleting the account, "Keep my account", deleting a recipe, the Close of a contributed variation, leaving or deleting a group, and an ended session on the Find page or on an opening photo import call `NavigationManager.BackOrTo` (`Services/NavigationHistory.cs`):

```mermaid
flowchart TD
    click["Back button, RSipe, sign-in, sign-out, delete"] --> before{"Is the entry before this one the target?"}
    before -->|yes| back["history.back()"]
    before -->|no| home{"Is the target the start screen?"}
    home -->|yes| replace["Replace this entry with the start screen"]
    home -->|no| push["Push the address, as a link does"]
```

The admin's Delete on a recipe page replaces the entry also when the target is Find (`BackOrReplace`), so Back never opens the deleted recipe.

- **The trail:** `js/app.js` wraps `history.pushState` and `replaceState`. Each entry the page pushes keeps the address of the entry before it in its state (`rsipePrevious`, next to Blazor's own fields), without a `#fragment`. The browser keeps the state across a reload, so the trail survives one. `rsipe.history.previous()` reads it, and is null for the first entry of a window and for an entry the script did not make. A replace keeps what the entry knows. In a browser tab, Back, a replace, then Forward leaves the old address in the entry ahead; the installed app has no Forward button. `tests/js/app-history.test.mjs` runs the trail in a fake browser.
- **After a save or an import:** Publish, Save and Save as draft in the editor, a saved contributed variation and a finished import take their own entries out of the history, so Back from the result leaves it: see [the editor's entries](#the-editors-entries) and the sections after it.
- **No dead end:** a page opened with no entry before it (a link, a restart) and its back button to Recipes replace the page with the start screen, so Back there leaves the app.
- **Other entries:** the cooking page's own entries (`CookingHistory`) and the entries of the popup menus and of the sort, filters and Who's eating [sheets](sheets.md) (`PopupHistory`, [record 12](../decisions/20261210-navigation.md#12-what-does-the-phones-back-button-do-while-a-popup-menu-is-open)) push and pop entries at the same address. A popup menu that is removed while open (the page took it away with no move) takes its entry off again; after a move to another address nothing is taken off. A reload keeps an open menu's entry, but the menu is closed and Blazor has no state for it, so `js/app.js` takes it off with `history.back()` at its start, before .NET starts, when the entry's state is `popup-menu` (the same string as `PopupHistory.State`, each names the other): the first Back after the reload goes to the page before. The entry ahead stays: a browser tab's Forward onto it opens no menu. A choice run through `PopupMenuBase.PickAsync` must not move to another address at once: it does not wait for the Back that takes the entry off, and no such choice exists. The Make it popup's links, "Add a variation" in the "+" menu, "Make my own version" there (for a recipe with no variations to ask about), "History" and "Translation" in the More menu and the Who's eating panel's "Your groups" button replace the menu's entry instead (`MakeItPill`, `RecipeAddMenu`, `RecipePage`, `RecipeMoreMenu`, `GoButton` with `Replace`).
- **Modifier clicks:** links that run their move with `@onclick:preventDefault` open in the same tab on Ctrl+click or Shift+click ([which links](focus-and-long-press.md#a-long-press-on-a-control)). The long press menu of a link, with "Open in new tab", is off in the app already.
- **Checked (Zenfone 9, Android 14, Chrome 158, installed app, 17 Dec 2026):** start, a recipe, the back button to Recipes keeps `history.length` at 2, and Back closes the app, also after a reload of the recipe page.
- ⚠️ UNCERTAIN: on Roel's Pixel, Back on the start screen of the installed app shows a black, dead page before a second Back closes the app. The Zenfone does not show it, and no code reads or pushes an entry at the start. If it still shows, it is a check on the Pixel after the deploy (requires human review).

## The editor's entries

The editor pushes an entry for each of its pages (page 2 and 3, and a recipe's `edit` pages), so the Back button steps through them while the member edits: page 3, page 2, page 1, then the page before the editor.
After a save the editor's pages must not stay in the history: Back from the recipe would open a closed editor. `js/app.js` marks each entry at an editor address (`/recipes/new`, `/recipes/{id}/edit` and below) with `rsipeEditor = { depth, before }` in its state, next to `rsipePrevious`:

- `depth` counts the entries of this editor visit up to and including this one (the first is 1).
- `before` is the address of the entry before the first one, or null when that is not known.
- A push from a page that is not an editor starts at 1. A push from an editor entry adds 1 and keeps `before`. A replace keeps the entry's place. The first entry of a window has no state, so it counts as 1 for the push after it.
- The browser keeps the state over a reload, so the count survives one.

`NavigationManager.LeaveEditorAsync` (`Services/NavigationHistory.cs`) runs after Publish, Save and Save as draft ([record 20](../decisions/20261210-navigation.md#20-what-does-back-do-after-the-editor-saves)):

```mermaid
flowchart TD
    save["Publish, Save, Save as draft"] --> counted{"Does the entry have a depth?"}
    counted -->|no| replace["Replace this entry with the recipe"]
    counted -->|yes| known{"Is the entry before the editor known?"}
    known -->|no| first["Go back to the editor's first page, replace it with the recipe"]
    known -->|yes| same{"Is that entry the recipe?"}
    same -->|yes| go["history.go(-depth): the recipe is shown"]
    same -->|no| other["Go back depth entries, wait for the move, push the recipe"]
```

| Where the editor was opened | After Publish, the history is | Back goes to |
|---|---|---|
| From a recipe's Edit button | Home, recipe | Home |
| From the start screen's New recipe | start screen, recipe | the start screen |
| By its address (no entry before it) | the recipe, in place of the editor's first page | the page before the editor, if any |

`rsipe.history.goAndWait(delta)` is `history.go(delta)` that settles on the `popstate` it causes, so the push comes after the move. It returns false, with a console warning, when no move comes within 1 s: the recipe then replaces the entry instead of being pushed.

## A saved contributed variation

The form of a contributed variation (`ContributedVariationPage`) is one entry on the recipe. After a save the recipe is shown with the new variation picked, in place of the form: `ReplaceRecipeAsync` goes back one entry when the entry before is that recipe, then replaces the entry with the recipe at `?variation=`. The history holds the recipe once, and Back leaves it.

## A restored version

The [recipe history](recipe-history.md) is two entries on the recipe: History, then a version. After a restore the recipe is shown in their place: `LeaveVersionAsync` goes back one entry when the entry before is that History page, then goes back to the recipe page when that is before it (also one with a query, such as `?variation=`), or replaces the entry with the recipe. So Back from the recipe does not show the history again.

The back button of the History page goes back to the recipe page before it, also one with a query (a picked variation, `?from=find`): `BackOrToAnyQuery`. So the recipe shows as it was left, and is in the history once.

## Translation corrections

The [correction page](translation-corrections.md) is one entry on the recipe, opened by "Improve" under a translated recipe or by the menu row "Translation". Its address keeps the recipe page's query (`?variation=`, `from=find`), so the way back is the same page. Both ways in leave the recipe as the entry before (the menu row takes the place of the open menu's own entry), so after Save, and after a Save with nothing changed, `BackOrReplace` goes back one entry. A page opened by its address has no such entry and is replaced with the recipe.

## Import

After an import from a link, or a pasted text the device read (no job was made), the new recipe page replaces the Import page, so Back from it goes to the page before Import (`BackOrReplace("recipes/new")`: back when the entry before is the New recipe page, else replace). Import opened by its address has no such entry, and is replaced.

A photo import and a text import that became a job go to Home once the photos or the text are sent (`LeavePhotoImportAsync`, [record 22](../decisions/20261210-navigation.md#22-does-back-still-show-the-empty-new-recipe-page-after-a-photo-import)):

| The entry before Import | The move | Back on Home then goes to |
|---|---|---|
| The New recipe page (Home, New recipe, Import) | Back one entry, and Home replaces it | the page before New recipe: after that order, Home again |
| Home (a failed job's "Try again") | `history.back()` | the page before Home, if any |
| Another page, or not known | Home replaces Import | the page before Import, if any |

So Back never shows the empty New recipe page. The job's card on Home opens `/recipes/import/{id}` (`ImportJobPage`), which the new recipe page replaces the same way as a direct import, so Back goes to Home.

## Checked

Firefox and Chrome with Playwright on a local run, 19 Dec 2026, phone width: the three cases of the table, Back through page 3, 2 and 1, a recipe opened by address (`history.length` the same after Publish), a saved contributed variation, and an import from New recipe and by address. In the new-recipe case the start screen shows for about 20 to 30 ms (one or two frames) between the move back and the push of the recipe (a MutationObserver on the page's root, Firefox 26 ms, Chrome 21 ms). ⚠️ UNCERTAIN: the flash is not measured on a phone (requires human review).

## Files

- `src/RSipe.Client/Services/NavigationHistory.cs` (`BackOrTo`, `BackOrToAnyQuery`, `LeaveEditorAsync`, `ReplaceRecipeAsync`, `BackOrReplace`, `LeavePhotoImportAsync`; `tests/RSipe.App.Tests/PhotoImportLeaveTests.cs`), `src/RSipe.Client/Services/BrowserHistory.cs`, `src/RSipe.Client/wwwroot/js/app.js` (the history trail and the drop of a leftover popup menu entry at start)
- `src/RSipe.Client/Components/PopupHistory.cs`, `src/RSipe.Client/Components/PopupMenuBase.cs`, `src/RSipe.Client/Components/RecipeMoreMenu.razor`, `src/RSipe.Client/Pages/TranslationPage.razor`
- `src/RSipe.Client/Pages/Editor/EditSteps.razor`, `src/RSipe.Client/Pages/ContributedVariationPage.razor`, `src/RSipe.Client/Pages/ImportPage.razor`, `src/RSipe.Client/Pages/ImportJobPage.razor`
- `tests/js/app-history.test.mjs` (the trail, the editor's count, `goAndWait`)
