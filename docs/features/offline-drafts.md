# Offline drafts

A new recipe can be typed, or [imported from pasted text](import.md), and saved without a connection, and so can a change to a recipe the device has a [copy](offline-recipes.md) of. It shows as "Not sent yet", opens, cooks and goes on the shopping list, and is sent by itself when the connection is back. Typed text also survives a reload or a closed app. Reading recipes offline is [Offline recipes](offline-recipes.md).

## A save

Every save of the editor goes to the device first, then to the server (`Outbox`).

```mermaid
sequenceDiagram
    participant Editor
    participant Outbox
    participant Device as localStorage
    participant API
    Editor->>Outbox: Keep(save)
    Outbox->>Device: the save, with a negative id for a new recipe
    Editor->>Outbox: SendAsync(id)
    Outbox->>API: POST (with createKey) or PUT
    alt 200 or 201
        API-->>Outbox: the recipe
        Outbox->>Device: nothing left to send, drop it
    else no answer, 503 or 429
        Outbox-->>Editor: "Saved on this device"
        Note over Outbox: tries again every 30 s and on reconnect
    else 400, 403, 404, 409 or 413
        API-->>Outbox: the reason
        Outbox->>Device: keep the save and the reason, send it no more
    end
```

- **A save that lands** is written to the [offline copy](offline-recipes.md) at once, also when the fetch after it fails.
- **The editor waits** for the send. With an answer it goes on as before. With none, "Next" and "Save" go on too, with the line "Saved on this device. It is sent when there is a connection.", also for a published recipe: that save goes live when it is sent. Publish stays on the page, with the line "Saved here, not published: that needs a connection." So does a save with a package photo to send or a photo to remove: only the [dish photo](#a-dish-photo) is kept on the device.
- **Sent again:** a call with no answer may have landed. It is sent again as it was, before any newer save of the same recipe. The server makes no second recipe and reads no conflict from it ([Recipe API](recipe-api.md#a-create-or-save-that-is-sent-again)). After a create sent again, the next save goes on version 1, so a change made elsewhere in the meantime is not written over.
- **Refused:** the recipe keeps what was typed, and the recipe page and the editor show why. A new save from the editor is sent again. A recipe changed on another device (409) asks [what to keep](#a-recipe-that-changed-elsewhere). A recipe that is gone from the server (404 or 403) shows from the device, and its delete button drops it there. A waiting edit of the admin to another member's recipe keeps that author (`DeviceRecipe.Other`), so it never shows as the admin's own draft.
- **Order:** one call at a time, the oldest save first. A 401 ends the session.
- **Retries:** after a failed call, a reconnect within 30 s sends nothing: the retry does, so a call that fails while the health check answers does not repeat without a pause.
- **Too many new recipes:** over the [daily limit](recipes.md#daily-limits) a create answers 429. The editor goes on as without a connection, and its note says that there were too many and when to try again. A publish, or a photo that only the server can take, keeps the page and says so. New recipes wait for the `Retry-After`; edits still go.

## A change that waits

While a save of a recipe on the server waits, or is refused, the recipe page, cooking mode and the shopping list show the typed version (`DeviceView.Over`, laid over the server's answer or the copy at each read). Photos, the pin and what other members added stay the server's; their [variations](contributed-variations.md) point at lines and steps by position, so they are left out while the edit changes those (a shopping list that holds one says it is gone and uses the original until the save lands, and after that too when the edit leaves the variation [needing an update](contributed-variations.md)). What the server and the copy keep does not change ([record 16 of Offline use](../decisions/20261221-offline-use.md#16-which-version-do-pages-show-while-an-offline-edit-waits)). A save drops cooking mode's [kept place](cooking-mode-details.md#the-place-is-kept) of the recipe: its positions of lines and steps may no longer fit.

## A recipe that changed elsewhere

A 409 keeps the device's version and asks on the recipe page and in the editor (`ConflictChoice`). Both buttons need a connection; a "Keep mine" that fails while online says so.

```mermaid
flowchart LR
    Refused["409: changed on another device"] --> Mine["Keep mine"]
    Refused --> Other["Keep the other"]
    Mine -->|"read the server's version number, send again"| Server["The typed version is on the server"]
    Other -->|"confirm in a sheet"| Drop["The typed version and its waiting photo are dropped"]
```

A second 409, from a save made between the read and the send, asks again.

## A dish photo

A picked dish photo is kept on the device when the recipe is saved, before the save is sent. The recipe page and the editor show it with "Photo not sent yet". It is sent after the recipe is on the server and no save of it waits, and tried again like a save; after the server's photo limit (429), or a read that fails, the next try is 15 minutes later. A photo the server refuses stays on the device, with the reason on the recipe page and in the editor, until the member picks another or removes it. "Remove photo" on a waiting photo drops only that one, after an upload that is under way.

When the browser can't keep the recipe or the photo, the editor sends it itself after the save. The package photo, and removing a saved photo, need a connection. Both wait for an upload that is under way, so an older photo never lands after them.

## Typing

While the editor is open, it keeps the form on the device every 500 ms when it changed, and once more when a page of the editor closes. The form is kept as typed (`StoredForm`): a half-typed number stays as it is, and a [copy](copy-a-recipe.md) keeps its "Based on" line. An ingredient line that is still in its input form, before "Add", is not part of it, and "Ready in" counts once its field is left. "Back" on page 1 drops typing that no save took; a save that waits stays.

## A new recipe on the device

A recipe the server never got has a negative id, which is used only once. `RecipeCopies.GetAsync` builds the recipe from the kept form (`DeviceView`), so the recipe page, cooking mode and the shopping list show it as the member's own draft. Its page has no share, pin, publish or week plan. The delete button works offline, unless a create was sent and got no answer.

When the create lands, the recipe goes on under the server's id: the shopping list, cooking mode's kept place and running step timers are renamed, an open page moves to the new address (an open shopping list keeps the recipe), and an old address still leads there. When another tab sent it, the shopping list takes the new id when it next loads, and an open editor when it next draws.

## When things are sent

- After the first render, and each time the connection comes back. Nothing is sent before `GET /api/v1/me` named the member (or login is off), so work never goes up under another member's session.
- After sending what waited, the start screen's list is loaded again and the [copies](offline-recipes.md#the-sync) follow.

## The ingredient list

The editor's ingredient field and the import's cups need the catalogue. The device keeps the ingredient names and the grams per cup (`KeptIngredients`), fetched in the background at most once a day, and also when no grams per cup are kept yet. Without a connection, or with no answer, the kept list is used.

With a connection, the screens that need the ingredient names (the editor, a contributed variation, the imports, the search filters, the food rules, a group's page and the admin pages that pick an ingredient) share one list in memory, so it is asked once ([record 3 of Loading](../decisions/20261215-loading.md#3-does-the-app-keep-the-ingredient-list-in-memory)). It is asked again:

- after a call that can change it, also a failed one: create, save, publish, delete or restore a recipe; add, save or remove a contributed variation; the admin's add, change and remove of an ingredient;
- after a save that names ingredients of the list (food rules, a group's food rules, a new swap), also a refused one, so a screen opened after it has a list without a removed ingredient;
- after an hour, for what another member or a deploy added, and at the next app start;
- after a sign-out, an ended session or a sign-in as another member, because the list holds the member's own ingredients.

An answer that was on its way during such a change is shown but not kept. A new ingredient's name in the other language comes from the [translation](translations.md) after the save, so it can take up to an hour to show here.

## Where it is kept

`localStorage`, keys `rsipe.drafts` (recipes with unsent work), `rsipe.drafts.aside` (unsent work of an [ended session](#signing-out)), `rsipe.photos` (the waiting photos), `rsipe.ingredients`, `rsipe.ingredients-at` and `rsipe.grams-per-cup`. The photos' bytes are in IndexedDB `rsipe-pending-photos` (`js/photo.js`). A write is done when it returns, so typing survives a closed app. All of it is apart from the offline copies, so a failure of their database does not touch unsent work. When the browser refuses a write (storage full), the editor says to keep the app open until the recipe is sent. A stored value that can't be read is logged and set aside under `rsipe.drafts.unreadable`.

## Signing out

A sign-out on a device with unsent work asks first, with the number of recipes, and "Sign out and delete". "Delete my account" deletes it too.

A session that ends by itself (a sign-out on all devices, 180 days without use, a year after the sign-in, a login that was turned off) keeps it ([record 15 of Offline use](../decisions/20261221-offline-use.md#15-what-happens-to-unsent-work-when-a-session-ends-by-itself)): it is set aside, shown to nobody, and comes back when the same member signs in again. A sign-in as another member deletes it.

The connection icon's panel says how many recipes wait.

## Tests

`OutboxTests` (what is sent and kept, resends, retries, refusals, order, the conflict choice, waiting photos), `DeviceRecipeTests` (the stored form, the recipe the pages show, the kept list), `SessionEndTests` (what a session end keeps), `tests/js/photo.test.mjs` (the kept photo), `IngredientListMemoryTests` (the list in memory), `RecipeResendApiTests` (the server's side), `OfflineActionsMarkupTests`.

## Files

- `src/RSipe.Client/Services/Outbox.cs`, `DeviceRecipeStore.cs`, `DeviceRecipes.cs`, `DeviceRecipe.cs`, `DeviceProblem.cs`, `StoredForm.cs`, `DeviceView.cs`, `DeviceJsonContext.cs`, `SharedJson.cs`, `KeptIngredients.cs`
- `src/RSipe.Client/Services/RecipeEditor.cs`, `RecipeCopies.cs`, `RecipeApi.cs`, `IngredientAdminApi.cs`, `AccountApi.cs`, `GroupApi.cs`, `SwapApi.cs`, `ImportApi.cs`, `AccountStore.cs`, `ShoppingStore.cs`, `CookingStore.cs`, `StepTimerService.cs`, `src/RSipe.Lib/Cooking/CookingPlaces.cs`, `src/RSipe.Lib/Timers/TimerSet.cs`
- `src/RSipe.Client/Services/PendingPhotoStore.cs`, `PendingPhoto.cs`, `IPhotoFiles.cs`, `PhotoSlot.cs`, `PhotoScript.cs`, `AccountRefresh.cs`, `src/RSipe.Client/wwwroot/js/photo.js`
- `src/RSipe.Client/Pages/Editor/EditorPage.cs`, `EditBasics.razor`, `src/RSipe.Client/Components/EditorNotices.razor`, `ConflictChoice.razor`, `PhotoField.razor`, `RecipeTopRow.razor`, `RecipeText.cs`
- `src/RSipe.Client/Pages/RecipeList.razor`, `RecipePage.razor`, `RecipePage.State.cs`, `CookingPage.razor`, `CookingPage.Loading.cs`, `ShoppingPage.razor`, `ImportPage.razor`, `AccountPage.razor`, `src/RSipe.Client/Layout/ConnectionIcon.razor`, `MainLayout.razor`
- `src/RSipe.Client/Components/RecipeCardList.razor`, `RecipeAddMenu.razor`, `RecipeMoreMenu.razor`
- `src/RSipe.App/Recipes/RecipeOrchestrator.Save.cs` (the create key and the resent save)
