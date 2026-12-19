# History after a save

Back after a save, an import or a saved variation leaves the page that was just finished. How a plain move pushes an entry, and how a back button picks its target, is on the [Navigation](navigation.md#history-entries) page.

## The editor's entries

The editor pushes an entry for each of its pages (page 2 and 3, and a recipe's `edit` pages), so the Back button steps through them while the member edits: page 3, page 2, page 1, then the page before the editor. That stays as it was.

After a save the editor's pages must not stay in the history: Back from the recipe would open a closed editor. `js/app.js` marks each entry at an editor address (`/recipes/new`, `/recipes/{id}/edit` and below) with `rsipeEditor = { depth, before }` in its state, next to `rsipePrevious`:

- `depth` counts the entries of this editor visit up to and including this one (the first is 1).
- `before` is the address of the entry before the first one, or null when that is not known.
- A push from a page that is not an editor starts at 1. A push from an editor entry adds 1 and keeps `before`. A replace keeps the entry's place. The first entry of a window has no state, so it counts as 1 for the push after it.
- The browser keeps the state over a reload, so the count survives one.

`NavigationManager.LeaveEditorAsync` (`Services/NavigationHistory.cs`) runs after Publish, Save and Save as draft ([record 27](../decisions/20261210-navigation.md#27-what-does-back-do-after-the-editor-saves)):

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

## Import

After an import the new recipe page replaces the Import page, so Back from it goes to the page before Import (`BackOrReplace("recipes/new")`: back when the entry before is the New recipe page, else replace). Import opened by its address has no such entry, and is replaced.

## Checked

Firefox and Chrome with Playwright on a local run, 19 Dec 2026, phone width: the three cases of the table, Back through page 3, 2 and 1, a recipe opened by address (`history.length` the same after Publish), a saved contributed variation, and an import from New recipe and by address. In the new-recipe case the start screen shows for about 20 to 30 ms (one or two frames) between the move back and the push of the recipe (a MutationObserver on the page's root, Firefox 26 ms, Chrome 21 ms). ⚠️ UNCERTAIN: the flash is not measured on a phone (requires human review).

## Files

- `src/RSipe.Client/Services/NavigationHistory.cs` (`LeaveEditorAsync`, `ReplaceRecipeAsync`, `BackOrReplace`), `src/RSipe.Client/Services/BrowserHistory.cs`, `src/RSipe.Client/wwwroot/js/app.js`
- `src/RSipe.Client/Pages/Editor/EditSteps.razor`, `src/RSipe.Client/Pages/ContributedVariationPage.razor`, `src/RSipe.Client/Pages/ImportPage.razor`
- `tests/js/app-history.test.mjs` (the editor's count, `goAndWait`)
