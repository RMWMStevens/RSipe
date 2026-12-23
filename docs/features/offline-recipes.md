# Offline recipes

The start screen lists "my recipes": the member's own, the ones they pinned or added and those of their [groups](groups.md). The device keeps a full copy of each of them. When the API can't be reached, the recipe page, [cooking mode](cooking-mode.md) and the [shopping list](shopping-list.md) read that copy, with a line that says so. The device also keeps the [photos](photos.md) of those recipes, so the cards and the recipe page show them without a connection ([Photos](#photos)).

```mermaid
flowchart TD
    List["Start screen: fresh list<br/>(by=home, with each recipe's version,<br/>content stamp and notes stamp)"] --> Sync["RecipeCopies.SyncAsync"]
    Sync -->|"no copy, or an older one"| Fetch["GET /api/v1/recipes/id"]
    Fetch --> Store[("IndexedDB<br/>rsipe-copies")]
    Sync -->|"copy of a recipe not on the list"| Delete["Delete the copy"]
    Delete --> Store
    Page["Recipe page, cooking mode, shopping list"] --> Get["RecipeCopies.GetAsync"]
    Get -->|"the API answers"| Page
    Get -->|"API unreachable, or call failed or 503, and a copy exists"| Store
    Signout["Sign-out or a 401"] -->|"ClearAsync"| Store
    Sync -->|"then, one at a time"| Photo["GET .../photos/name[/small]"]
    Photo --> Files[("Cache API<br/>rsipe-photos")]
    Signout -->|"ClearAsync"| Files
    Img["img of a card or the recipe page"] --> Worker["Service worker"]
    Worker -->|"kept"| Files
    Worker -->|"not kept"| Network["Network"]
```

## What is kept

- **Which recipes:** every recipe on the start screen's list, drafts included, with the translation the API gives with it (`RecipeDetails.Translated`). A recipe the member only opened from Find is not kept. Pinning it puts it on the list, and its copy follows.
- **What a copy is:** the JSON of `RecipeDetails`, as the API sends it (`RSipeJsonContext`), under the recipe's id. A second small record per recipe holds its version, whether it has a translation, the names of its dish and box photo, its content stamp, its [notes stamp](personal-notes.md#how-the-device-keeps-up) and the format of its text (`RecipeCopyStore.Format`), so a sync reads no recipe text to compare. Raise the format whenever `RecipeDetails` or this record changes: a copy of another format counts as old, so the next sync fetches the recipe again, and a read of it (`RecipeCopyStore.GetAsync`, one read transaction over both stores in `js/copies.js`) finds nothing, so an old copy never shows with fields missing.
- **Where:** IndexedDB, database `rsipe-copies`, two stores: `meta` and `details`. Not `localStorage`: it holds about 5 MB per site, and the recipe list uses it already. Each copy is written in one transaction over both stores, so it is whole or not there. `js/copies.js` does the browser part; `BrowserRecipeCopies` calls it with `[JSImport]`, after loading the module on first use with `JSHost.ImportAsync` ([Fast start](../fast-start.md), rule 7).

## The sync

`RecipeCopies.SyncAsync` runs right after the start screen stores a fresh list, so after the first render and after a list that came from the API (never for the list kept on the device).

1. It reads the kept versions and compares them with the list (`RecipeCopyPlan.Of`). A recipe is fetched when it has no copy, when the copy's version is lower than the list's (`RecipeSummary.Version`, the server's recipe version), when the list has a translated name and the copy has no translation (a translation does not change the version), or when the copy's content stamp is lower than the list's (`RecipeSummary.ContentStamp`, see below), or when the copy's notes stamp differs from the list's (`RecipeSummary.NotesStamp`, [Personal notes](personal-notes.md#how-the-device-keeps-up)). A copy that is newer than the list, such as one just saved on this device, stays. A copy of a recipe that is not on the list is deleted.
2. It fetches the missing and old copies, 3 at a time. It stops at the first call that fails (the API is not there, or the session ended). A 401 also ends the session on this device ([Sign-out](#sign-out-and-a-refusing-browser)). It skips a recipe that is gone (404 or 403): the next list drops it. The next start screen load tries again.
3. When the copies are done, it keeps the [photos](#photos).
4. A call for a sync while one runs makes it run once more after it.

Other moments that change a copy:

- **Opening a recipe online** (`RecipeCopies.GetAsync`) saves the answer as the copy when the recipe is on the list.
- **A save, a publish or a [restore](recipe-history.md)** writes the server's answer to the copy, so a connection that drops right after leaves the saved version. Then it, or a photo change, fetches the recipe again (`RefreshAsync`), which adds the photo's name.
- **A late answer** with a lower version than one already written since the app started is not kept (`RecipeCopyStore.PutAsync`), so a slow sync can't undo a save.
- **A pin or an add** runs a sync: the recipe is on the list now and gets its copy. An unpin of another member's recipe takes it off the list at the next fresh list, unless it is an added one or a groupmate's, and the sync then deletes the copy.
- **Deleting a recipe** deletes its copy.
- **A saved or deleted [note](personal-notes.md)** is written into the copy, and its stamp into the list the app holds in memory (`RecipeCopies.KeepNotesAsync`).
- **A saved or removed [rating](ratings.md)** is written into the copy, and its average and count into the list (`RecipeCopies.KeepRatingsAsync`); a copy whose ratings differ from the list's is not shown as current while the API answers (`RecipeCopies.RatingsMatch`).
- **The pin state** is not kept in the copy: a copy shown offline takes it from the list on the device. **The add state** (`IsAdded`) is kept in the copy: `AddedRecipes` sets it there after each add or removal (`RecipeCopies.KeepAddedAsync`, [Added recipes](added-recipes.md#in-the-app)), and an online answer of the server replaces it on the page.
- **The content stamp:** `Recipe.ContentStamp` is a counter next to the version. It goes up by one for each photo put or remove, each contributed variation add, save or remove, each saved [translation correction](translation-corrections.md), and each admin change of an ingredient it uses (`RaiseContentStampAsync`, `RaiseStampsAsync`, in the transaction of the change), and once for each migration that raises it for the ingredients it changes (`RecipeStamps`: labels, weights, days fresh, and the word `RemoveCustardWord` clears), and never for the author's save, which raises the version. The version itself can't carry these: the editor's 409 after its own photo upload, the 409s of contributors and the author (`contributed-variations.md`), the paid translation per version and the cooking places keyed on the version all depend on it. The list and `RecipeDetails` carry the stamp (0 in the list kept on the device); a copy keeps the stamp it was made with.
- **What a copy can miss:** a later machine translation does not change the version or the stamp, so the copy shows it after the recipe is fetched again, as when it is opened online. The same holds for a new name or the deletion of the original in a copy's ["Based on" line](copy-a-recipe.md), and for a change only in the ingredient catalogue that a new seed makes without raising the stamp (a shop section, a staple flag, a pack size, a NEVO link or added search words): it changes no recipe version or stamp, so the copy keeps the old value until its recipe or the copy's format changes. A [rating](ratings.md) by someone else changes neither either, so the copy keeps the old stars until the recipe is fetched again: offline the sheet can show old stars, also of a member who left the group, where online that member is hidden at the next read. This is also why the copy is a fall-back: online, a page always fetches the recipe.

## Reading a copy

`RecipeCopies.GetAsync(id)` is `RecipeApi.GetAsync` with one change. When the API is marked unreachable (`ApiStatus.IsUnreachable`, see [Connection state](connection.md#how-it-works)) and a copy exists, it answers at once with the copy, without a call that could hang. Otherwise it makes the call, and when that fails (`Failed`: no network, an unreadable or unexpected answer) or the server says `Unavailable` (503), and a copy exists, it answers `Ok` with the copy and `FromCopy` set. A 401, 403 and 404 stay as they are: a copy never overrides what the server says about rights or a deleted recipe. A recipe with no copy shows the usual failure ("Try again").

- **Recipe page, cooking mode:** the line "No connection: this is the copy kept on this device." (`OfflineCopyNotice`). The page does not count a view then.
- **Shown while the API answers:** when the fresh list's version, content stamp and notes stamp equal the copy's, and its rating average and count equal the copy's ratings (`RecipeCopies.CurrentCopyAsync`), the recipe page and cooking mode draw the copy at once, with no line, and keep it when the answer is the same ([Loading](loading.md#recipes-kept-for-the-session)).
- **Shopping list:** reads each recipe on it the same way, with the same line when any is a copy. A list that holds a recipe with no copy shows the usual failure for the whole list.
- **The admin's note:** a copy holds the ["The admin replaced X with Y"](admin-ingredients.md#the-note-for-the-author) notes of the last answer; OK clears them in the copy (`RecipeCopies.KeepClosedAsync`), and a fresh answer with other notes replaces a shown copy (`IsSame`). A page that has a copy only because the API did not answer shows none. An admin's rename, label change or replacement raises the recipe's content stamp, so the copy is fetched again.
- **Not offline:** pinning, sharing, importing from a link or photos, publishing and the Find page need the API. While the app is offline they are off with the reason, and the top bar shows the offline icon ([Connection state](connection.md)). New recipes can be made offline, and recipes with a copy can be changed ([Offline drafts](offline-drafts.md)).

## Photos

After the copies, the sync keeps the photos of the same recipes, so the cards on the start screen and the recipe page show them without a connection.

- **Which:** for every recipe on the list, the small and the large file of each photo it shows or names: the card photo the list gives (`RecipeSummary.PhotoName`) and the dish and box photo its copy names. `PhotoCopyPlan.Of` compares that set with the kept files: it fetches what is missing and deletes what nothing names (a photo that changed, a recipe that left the list). A photo gets a new name when it changes, so a kept file is never old. The small files come first, because the cards show those.
- **Where:** the Cache API, in the cache `rsipe-photos`, each file as the answer to its own API path (`/api/v1/recipes/{id}/photos/{name}`, and `.../small`). `keepPhoto` in `js/copies.js` fetches it and stores only a 200.
- **How a page gets it:** no page changes. The service worker answers a GET of such a path from that cache, else from the network ([the service worker cache](service-worker.md#the-service-worker-cache)). Online, a kept photo comes from the cache too.
- **How the sync fetches:** one photo at a time, after the copies, so a first start does not compete with them. It stops at the first failure (no connection, a browser that refuses, a 401), skips a photo the API does not give (404), and stops early when another sync is waiting, so a pin does not wait for the photos of the last start. A 401 on a photo ends the session on this device, as one on a recipe does (`PhotoKeep.SignedOut`). The next start screen load goes on. Photos come over any connection: the browser can't tell mobile data from Wi-Fi.
- **A photo that changed:** it does not change the recipe's version but raises its content stamp, so the sync fetches the copy again (`RecipeCopyPlan`). That brings the new names, and the old files go.
- **Dev build:** the service worker of `dotnet run` does nothing, so only the published app shows kept photos without a connection.

## Sign-out and a refusing browser

- **Sign-out:** every end of a session empties `RecipeMemory` (`AccountStore.ForgetAsync`) and calls `RecipeCopyStore.ClearAsync` from `AccountStore.SignedOutAsync`, so the next member on the device sees none of the copies or photos. A sign-in of another member without a sign-out first clears them too. They hold private [notes](personal-notes.md) and drafts ([Accounts](accounts.md#the-app)). A start that finds "signed out" stored after a clean clear (`rsipe.account` is `out`, [Accounts](accounts.md#the-app)) makes no clear: nothing writes copies while signed out. A sync that gets a 401 for a recipe stops and ends the session as the pages do (`AccountStore.SessionEndedAsync`, once, after its fetches have stopped), which clears the copies, also one it wrote just before. A second tab reloads when the first one signs out ([Accounts](accounts.md#the-app)), which ends its sync; only an IndexedDB write already on its way can still land. Such a write, if it lands after the first tab's clear, stays until the first sync after the next sign-in. Clearing raises a counter (`Epoch`); a sync or a refresh that began before it writes nothing after it. It deletes the photo cache first (`clearPhotos` in `js/copies.js`), then the copies (`clear`). A photo that is still on its way goes into the cache object it opened before, which nothing reaches any more. The browser's own HTTP cache of viewed photos is emptied by the server's answer to sign-out and leaving, not by the app ([Photos](photos.md#security-and-privacy)).
- **A device without a connection** keeps its copies and photos after a "Sign out on all devices" elsewhere, until it connects again: its next call gets a 401, which ends the session there. The help text under that button says so.
- **The browser refuses** (a full disk, a private window without storage, no IndexedDB): `RecipeCopyStore` sends one [client error report](client-errors.md) (`ClientErrorLogger.ReportHandled`, not a Critical log: that one shows the error bar), sets `IsBroken`, and does nothing more with the copies until the app restarts. The app keeps working online. Clearing still runs. A clear that fails also sets `IsBroken`, because some copies may be left: none is read after that.
- **A refusing browser and the photos:** a full disk, no Cache API, or a photo cache that can't be cleared, stops only the photos (`RecipeCopyStore.PhotosBroken`), with one error report of its own ("The browser refused the offline photos"). The copies of the texts stay in use: the photos are most of the storage, and a full disk from them must not take the recipes away. With the copies broken, the photos stop too, because what to keep follows from the copies.
- **A copy that can't be read** is deleted, so the next sync fetches the recipe again.

## Fast start

Nothing here runs before the first render: the sync starts after the list's answer, and `js/copies.js` loads when a copy is first read, written or cleared. The clear at a session's end also runs at a start where `GET /api/v1/me` answers 401 (the top bar's check, [Accounts](accounts.md#the-app)) and the device did not keep "signed out" after a clean clear, so a visitor who is not signed in loads the module and opens the database after the first render once, and again at each start after a clear that failed. The services only hold references when created: their constructors do no work. The photos start after the copies, so also after the first render. The service worker's check of a request's path is one pattern match.

## Tests

`RecipeCopyPlanTests` (the comparison, the content stamp), `PhotoCopyPlanTests` (which photos to fetch and delete), `RecipeCopyStoreTests` (the store with a failing browser, the epoch, the format, the photo calls), `RecipeCopiesTests` (the sync against a fake API, the fall-back and what it never overrides), `RecipeCopyPhotosTests` (the photos after the copies; both start from `Support/RecipeCopiesBase.cs`), `SessionEndTests` (sign-out clears the copies), `RecipeApiTests` (the version in the list), `PhotoApiTests` and `ContributedVariationApiTests` (each change raises the stamp and leaves the version alone). `tests/js/copies.test.mjs`: the photo functions of `js/copies.js` with a fake Cache API. The service worker with a real browser is checked with Playwright on the published app.

## Files

- `src/RSipe.Client/wwwroot/js/copies.js`, `src/RSipe.Client/wwwroot/service-worker.published.js` (answers the photo paths)
- `src/RSipe.Client/Services/RecipeCopies.cs`, `AddedRecipes.cs`, `RecipeCopyStore.cs`, `RecipeCopyPlan.cs`, `PhotoCopyPlan.cs`, `IRecipeCopyBackend.cs`, `BrowserRecipeCopies.cs`, `ApiResult.cs` (`FromCopy`), `ApiStatus.cs`, `ClientErrorLogger.cs` (`ReportHandled`)
- `src/RSipe.Client/Components/OfflineCopyNotice.razor`
- `src/RSipe.Client/Pages/RecipeList.razor` (starts the sync), `RecipePage.razor` and `RecipePage.State.cs` (the load), `CookingPage.razor` and `CookingPage.Loading.cs` (the load), `ShoppingPage.razor`, `Editor/EditorPage.cs`, `Editor/EditBasics.razor`
- `src/RSipe.Lib/Recipes/RecipeSummary.cs` (`Version`, `ContentStamp`), `RecipeDetails.cs`, `src/RSipe.App/Recipes/RecipeOrchestrator.cs` (with `RecipeOrchestrator.List.cs`, `.Lines.cs` and `.Save.cs`), `ContentStampExtensions.cs`, `ContributionOrchestrator.cs`, `src/RSipe.App/Photos/PhotoOrchestrator.cs`, `src/RSipe.DAL/Seed/RecipeStamps.cs`, `src/RSipe.DAL/Entities/Recipe.cs`, `src/RSipe.DAL/Migrations/20261214201525_AddRecipeContentStamp.cs`
- `src/RSipe.Client/Services/AccountStore.cs` (`SignedOutAsync`)
