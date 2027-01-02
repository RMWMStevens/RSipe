# Recipe history

The author of a recipe, and the admin once it is published, can read it as it was before a later round of editing, and put that version back. The server keeps the versions for every recipe. A switch in [Settings](settings.md), "Show recipe history" ("Toon receptgeschiedenis"), off by default and kept per device, shows the way to them.

## When a version is kept

A round of editing ends after 3 hours without a change. The first save that changes the recipe after that keeps the recipe as it was, with the time of its last change (`Recipes.ContentChangedAt`, or `UpdatedAt` while that is empty).

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Editing: create
    Editing --> Editing: change within 3 h
    Editing --> Paused: 3 h without a change
    Paused --> Editing: change (keeps a version)
```

- A save by the admin of another member's recipe keeps a version every time it changes something, also within the 3 hours, so the author's text can be put back.
- A save that changes nothing and a publish keep nothing and do not restart the 3 hours.
- A refused or stale save keeps nothing: the version is written in the transaction of the save.
- A recipe keeps its newest 20 versions.
- A version holds what a save holds: every field, the ingredients, the steps and the author's variations. It does not hold photos, and it does not hold what belongs to others (contributed variations, translation corrections, notes, pins, views).
- Deleting the recipe deletes its versions. When a member leaves, the versions of their recipes are deleted, also of the published recipes that stay.

## Reading and restoring

With the switch on, the recipe page has "History" ("Geschiedenis") after Pin: on the author's own recipe, also a draft, and for the admin on another member's published recipe, also one of a member who left. On a phone it is a More menu row; a wide screen shows it as a [direct action button](recipe-page.md#direct-actions-on-a-wide-screen). It is not there for a recipe that only this device has, or while a save of the recipe waits on this device, and it is off while offline.

- **History** (`/app/recipes/{id}/history`): the versions, newest first, each with its day and time on the device's clock and what differs from the recipe now, such as "Different from now: 2 ingredients, 1 step".
- **A version** (`/app/recipes/{id}/history/{revisionId}`): the recipe as it was, to read, never translated, with ingredient names and units in the recipe's language ([Translations](translations.md#ingredient-lines)). A line, step or variation that is not the same now says "(different now)". "Restore" is there when something differs. A version that the limit of 20 dropped says "This version is no longer kept.", with a button to History.
- **Restore** asks nothing. It is a save of the version over the recipe: the recipe's version number goes up, a published recipe stays published, and translations, contributed variations and offline copies follow as after any save. A field the version never had (language, style, spice level) keeps the current value. The recipe as it is now is kept first, also within the 3 hours, so a restore can be undone the same way. A [translation correction](translation-corrections.md) goes as after any save: that of a changed name at once, that of another changed text once the sweep translates it again. A restore that changes the recipe's language removes those of the recipe and of the contributed variations without a language of their own. Then the recipe page shows, with a [short message](short-messages.md) that says which version is back.

```mermaid
sequenceDiagram
    participant Page as RecipeVersionPage
    participant API as RecipeOrchestrator
    participant DB as SQLite

    Page->>API: POST restore {version}
    API->>DB: Load the recipe and the version
    alt the recipe changed since the page loaded
        API-->>Page: 409, the page loads the version again
    else the version breaks a rule of today
        API-->>Page: 400 with the rule, nothing changes
    else
        API->>DB: Keep the recipe as it is, save the version over it
        API-->>Page: 200, the recipe
    end
```

The photos of now stay. A version with another source drops the box photo, as a save does. An ingredient of the version that no recipe uses any more comes back by the name the version kept, and one that the admin replaced by one other comes back as that one. One split into several comes back by its name. The differences count a replacement as the same ingredient, so it alone does not offer a restore.

After a restore, Back from the recipe does not show the history pages ([history after a save](history-after-a-save.md#a-restored-version)).

## Calls

The author, and the admin on a published recipe: another member gets 403 for a published recipe and 404 for a draft. The admin also gets 404 for another member's draft.

| Call | Answer |
|---|---|
| `GET /api/v1/recipes/{id}/history` | `RecipeRevisionList`: the name, and per version its id, time and differences |
| `GET /api/v1/recipes/{id}/history/{revisionId}` | `RecipeRevisionDetails`: the time, the recipe's version now, the recipe as it was and the differences |
| `POST /api/v1/recipes/{id}/history/{revisionId}/restore` `{ "version": n }` | The recipe after the save; 409 when `n` is not its version; 400 with the broken rules |

## Data

The table `RecipeRevisions` (`Id`, `RecipeId`, `SavedAt`, `Json`) holds one JSON text per version: the recipe in the shape of a save, and the names of its ingredients. A new optional field of a save needs no migration. The migration `AddRecipeHistory` adds the table and the nullable column `Recipes.ContentChangedAt`. The release before it does not set the column, so after a [rollback](../migrations.md) a version can be kept sooner than 3 hours. It also does not know the table: a member who leaves while it runs keeps the versions of their published recipes in the database.

The differences (`RecipeDiff` in `RSipe.Lib`) compare two saves: the fields, and per ingredient line, step and variation whether the other side has an equal one. One edited line counts once. Another order is named only when nothing else differs.

## Files

- [`src/RSipe.App/Recipes/RecipeOrchestrator.History.cs`](../../src/RSipe.App/Recipes/RecipeOrchestrator.History.cs), [`RecipeOrchestrator.Save.cs`](../../src/RSipe.App/Recipes/RecipeOrchestrator.Save.cs), [`RecipeRevisionData.cs`](../../src/RSipe.App/Recipes/RecipeRevisionData.cs), [`RecipeEndpoints.cs`](../../src/RSipe.App/Recipes/RecipeEndpoints.cs)
- [`src/RSipe.DAL/Entities/RecipeRevision.cs`](../../src/RSipe.DAL/Entities/RecipeRevision.cs)
- [`src/RSipe.Lib/Recipes/RecipeDiff.cs`](../../src/RSipe.Lib/Recipes/RecipeDiff.cs)
- [`src/RSipe.Client/Pages/RecipeHistoryPage.razor`](../../src/RSipe.Client/Pages/RecipeHistoryPage.razor), [`RecipeVersionPage.razor`](../../src/RSipe.Client/Pages/RecipeVersionPage.razor), [`src/RSipe.Client/Components/RecipeVersion.razor`](../../src/RSipe.Client/Components/RecipeVersion.razor), [`HistoryText.cs`](../../src/RSipe.Client/Components/HistoryText.cs), [`src/RSipe.Client/Services/HistoryChoice.cs`](../../src/RSipe.Client/Services/HistoryChoice.cs)
