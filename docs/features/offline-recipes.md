# Offline recipes

The start screen lists "my recipes": the member's own, the ones they pinned and those of their [groups](groups.md). The device keeps a full copy of each of them. When the API can't be reached, the recipe page, [cooking mode](cooking-mode.md) and the [shopping list](shopping-list.md) read that copy, with a line that says so. The copies are text only: the [photos](photos.md) of a recipe need a connection.

```mermaid
flowchart TD
    List["Start screen: fresh list<br/>(by=home, with each recipe's version)"] --> Sync["RecipeCopies.SyncAsync"]
    Sync -->|"no copy, or an older one"| Fetch["GET /api/v1/recipes/id"]
    Fetch --> Store[("IndexedDB<br/>rsipe-copies")]
    Sync -->|"copy of a recipe not on the list"| Delete["Delete the copy"]
    Delete --> Store
    Page["Recipe page, cooking mode, shopping list"] --> Get["RecipeCopies.GetAsync"]
    Get -->|"the API answers"| Page
    Get -->|"API unreachable, or call failed or 503, and a copy exists"| Store
    Signout["Sign-out or a 401"] -->|"ClearAsync"| Store
```

## What is kept

- **Which recipes:** every recipe on the start screen's list, drafts included, with the translation the API gives with it (`RecipeDetails.Translated`). A recipe the member only opened from Find is not kept. Pinning it puts it on the list, and its copy follows.
- **What a copy is:** the JSON of `RecipeDetails`, as the API sends it (`RSipeJsonContext`), under the recipe's id. A second small record per recipe holds its version, whether it has a translation and the format of its text (`RecipeCopyStore.Format`), so a sync reads no recipe text to compare. Raise the format whenever `RecipeDetails` changes: a copy of another format counts as old, so the next sync fetches the recipe again.
- **Where:** IndexedDB, database `rsipe-copies`, two stores: `meta` and `details`. Not `localStorage`: it holds about 5 MB per site, and the recipe list uses it already. Each copy is written in one transaction over both stores, so it is whole or not there. `js/copies.js` does the browser part; `BrowserRecipeCopies` calls it with `[JSImport]`, after loading the module on first use with `JSHost.ImportAsync` ([Fast start](../fast-start.md), rule 7).

## The sync

`RecipeCopies.SyncAsync` runs right after the start screen stores a fresh list, so after the first render and after a list that came from the API (never for the list kept on the device).

1. It reads the kept versions and compares them with the list (`RecipeCopyPlan.Of`). A recipe is fetched when it has no copy, when the copy's version is lower than the list's (`RecipeSummary.Version`, the server's recipe version), or when the list has a translated name and the copy has no translation (a translation does not change the version). A copy that is newer than the list, such as one just saved on this device, stays. A copy of a recipe that is not on the list is deleted.
2. It fetches the missing and old copies, 3 at a time. It stops at the first call that fails (the API is not there, or the session ended), and skips a recipe that is gone (404 or 403): the next list drops it. The next start screen load tries again.
3. A call for a sync while one runs makes it run once more after it.

Other moments that change a copy:

- **Opening a recipe online** (`RecipeCopies.GetAsync`) saves the answer as the copy when the recipe is on the list.
- **A save, a publish or a photo change in the editor** fetches the recipe again and keeps it (`RefreshAsync`), so the copy has the photo's name too.
- **A pin** runs a sync: the recipe is on the list now and gets its copy. An unpin of another member's recipe takes it off the list at the next fresh list, and the sync then deletes the copy.
- **Deleting a recipe** deletes its copy.
- **The pin state** is not kept in the copy: a copy shown offline takes it from the list on the device.
- **What a copy can miss:** a variation another member adds to the member's recipe, a photo change and a later machine translation do not change the recipe's version, so the copy shows them after the recipe is opened online or saved. This is also why the copy is a fall-back: online, a page always fetches the recipe.

## Reading a copy

`RecipeCopies.GetAsync(id)` is `RecipeApi.GetAsync` with one change. When the health check has marked the API unreachable (`ApiStatus.IsUnreachable`, after its own 10 second timeout) and a copy exists, it answers at once with the copy, without a call that could hang. Otherwise it makes the call, and when that fails (`Failed`: no network, an unreadable or unexpected answer) or the server says `Unavailable` (503), and a copy exists, it answers `Ok` with the copy and `FromCopy` set. A 401, 403 and 404 stay as they are: a copy never overrides what the server says about rights or a deleted recipe. A recipe with no copy shows the usual failure ("Try again").

- **Recipe page, cooking mode:** the line "No connection: this is the copy kept on this device." (`OfflineCopyNotice`). The page does not count a view then.
- **Shopping list:** reads each recipe on it the same way, with the same line when any is a copy. A list that holds a recipe with no copy shows the usual failure for the whole list.
- **Not offline:** the editor, pinning, sharing, importing, creating and the Find page need the API, and fail as they do without a copy ([Retry banner](retry-banner.md)).

## Sign-out and a refusing browser

- **Sign-out:** every end of a session calls `RecipeCopyStore.ClearAsync` from `AccountStore.SignedOutAsync`, so the next member on the device sees none of the copies: they hold drafts ([Accounts](accounts.md#the-app)). Clearing raises a counter (`Epoch`); a sync or a refresh that began before it writes nothing after it.
- **The browser refuses** (a full disk, a private window without storage, no IndexedDB): `RecipeCopyStore` sends one [client error report](logging.md) (`ClientErrorLogger.ReportHandled`, not a Critical log: that one shows the error bar), sets `IsBroken`, and does nothing more with the copies until the app restarts. The app keeps working online. Clearing still runs. A clear that fails also sets `IsBroken`, because some copies may be left: none is read after that.
- **A copy that can't be read** is deleted, so the next sync fetches the recipe again.

## Fast start

Nothing here runs before the first render: the sync starts after the list's answer, and `js/copies.js` loads only then: at the sync, at a read after a failed call or an unreachable API, or at the clear of a session's end. That clear also runs at each start where `GET /api/v1/me` answers 401 (the top bar's check, [Accounts](accounts.md#the-app)), so a visitor who is not signed in loads the module and opens the database after the first render too. The services only hold references when created: their constructors do no work.

## Tests

`RecipeCopyPlanTests` (the comparison), `RecipeCopyStoreTests` (the store with a failing browser, the epoch, the format), `RecipeCopiesTests` (the sync against a fake API, the fall-back and what it never overrides), `SessionEndTests` (sign-out clears the copies), `RecipeApiTests` (the version in the list).

## Files

- `src/RSipe.Client/wwwroot/js/copies.js`
- `src/RSipe.Client/Services/RecipeCopies.cs`, `RecipeCopyStore.cs`, `RecipeCopyPlan.cs`, `BrowserRecipeCopies.cs`, `ApiResult.cs` (`FromCopy`), `ApiStatus.cs`, `ClientErrorLogger.cs` (`ReportHandled`)
- `src/RSipe.Client/Components/OfflineCopyNotice.razor`
- `src/RSipe.Client/Pages/RecipeList.razor` (starts the sync), `RecipePage.razor`, `CookingPage.razor`, `ShoppingPage.razor`, `Editor/EditorPage.cs`, `Editor/EditBasics.razor`
- `src/RSipe.Lib/Recipes/RecipeSummary.cs` (`Version`), `src/RSipe.App/Recipes/RecipeOrchestrator.cs`
- `src/RSipe.Client/Services/AccountStore.cs` (`SignedOutAsync`)
