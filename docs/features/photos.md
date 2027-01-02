# Photos

A recipe can have one photo of the dish, and a recipe from a product can also have a photo of the box. The author, or the admin on a published recipe, adds them in the editor. They show on the recipe page, as a small square on the list card, and on the shared page, and the shared page's link preview uses one. Requirements: the dish photo feature's R1 to R15.

## What the user sees

- **In the editor** (page 1): a "Dish photo" field that, while it holds no photo, is the same tile as the import's photo picker (`PhotoTile`): a camera icon and "Add photo", the label of a hidden file input, 128 px high, a soft fill without an edge. With a photo it shows the preview (the small 320 px version of a saved photo) across the field, cut to 16:9, with two buttons on it: "Change photo" and a bin named "Remove photo". With the source set to Product, a "Package photo" field of the same kind shows under the product fields. A photo can be added to a recipe that was not saved yet. The import's own picker, with its pages, is in [Photo import](photo-import.md#what-the-user-sees).
- **On the recipe page:** the dish photo under the title at the full width of the column, at its own aspect ratio and at most 60% of the screen height. The box photo shows at most 64 px wide next to the source badge. A recipe without photos shows no image. Neither prints: `css/print.css` hides both.
- **On the list:** a card shows a square: the box photo for a product recipe that has one, else the dish photo. In Calm it is 80 px at the left, and a card without a photo shows a tile with a pot. In Ink and yellow it is 72 px at the right, and a card without a photo has nothing there.
- **On the shared page** (`/r/{code}`): the dish photo under the title (else the box photo), and the box photo next to the source badge when the dish photo is on top. The link preview uses the dish photo, else the box photo, else the app icon. See [Share links](share-links.md).
- **Decorative:** the photos on the recipe page, the cards and the shared page have `alt=""`, because the name stands next to them. The editor's preview has the alt text "Dish photo" or "Package photo".

### When a photo is saved

A picked or removed photo is a pending change in the editor. It is sent after the recipe saves, so a recipe's own save is never held back by a photo:

| Recipe | The photo goes at |
|---|---|
| A new recipe or a draft | "Next" on page 1 and 2 (they save the draft), "Save as draft" and "Publish" on page 3 |
| A published recipe | "Save" on page 3 only, after the recipe saved, so other members never see half an edit |

"Back", the back button on page 1, drops the pending change. A photo call does not change the recipe's `version`, so the next save of the editor gets no 409 from it. It raises the recipe's `contentStamp` instead (see [Offline recipes](offline-recipes.md#the-sync)).

A dish photo is kept on the device at the save and sent from there, so a lost connection, an ended session or a closed app does not lose it ([Offline drafts](offline-drafts.md#a-dish-photo)); the page does not wait for it. When a package photo call or a removal fails, or a dish photo the browser can't keep, the recipe stays saved, the page stays, and a notice says so with "Try again". "Try again" sends the photo again (a second tap while it sends does nothing); then the author presses Next, Save or Publish again. A photo the server refuses on such a call ("Recipe saved, but not the photo. Pick another one and save again.") is dropped, and "Try again" shows only when another photo still waits. A 429 there says no more photos for now. A kept dish photo that is refused or limited behaves as [Offline drafts](offline-drafts.md#a-dish-photo) says.

When the author changes the source from Product to another kind, the editor cancels a box pick still in progress and drops its late answer. The "Package photo" field hides, with the note "The package photo is removed when you save". The save then removes the box photo.

While the field is off (a save or delete runs, or for the box photo the server is unreachable; the dish field stays on without a connection, only removing a saved photo is off) it keeps the keyboard focus ([Focus rings](focus-and-long-press.md#a-control-that-is-off-during-its-call)). After a pick, when nothing else has the focus, it moves to the stop button, and when the wait ends back to the field's file input; after a removal, to the control that takes its place ([Focus when a control is replaced](focus-and-long-press.md#focus-when-a-control-is-replaced)).

### While a picked photo is made ready

From the pick's `change` event until the preview or the error shows, the field holds a grey block in the photo's place, 16:9 like the preview, with the app's sweep (off under "reduce motion"), the words "Getting the photo ready…" and a round stop button named "Stop". A screen reader hears the words from a status region that is in the page before the pick; the visible words in the block are `aria-hidden`, so they are not read twice. Meanwhile Next (pages 1 and 2), Save, Save as draft and Publish are off with `aria-disabled` and keep the focus, and the notices' "Try again" and "Keep mine" start no send; Back stays on. The package photo's wait holds them only while the source is Product, the only case its field shows. Pages 2 and 3 show no photo field, so the same words show there in the status region under the buttons while a wait runs. The stop button ends the wait at once and brings back what the field showed before. An answer that comes late, after the stop, after the editor closed or loaded another recipe (including closing and reopening the same id), after the source leaves Product, or after a newer pick, is dropped and its bytes are freed, so a photo never lands on another recipe and leaves no busy state behind. An unreadable file or a failed script shows "This photo can't be read…", and the photo that was there before is back.

While the page itself sends a photo of the saved recipe (a package photo, or a dish photo the browser can't keep), "Sending the photo…" shows under the buttons of all three editor pages, in a status region; it goes when the send ends, also when it fails, and it shows again after "Try again". A save without a photo to send, a removal included, never shows it, and a dish photo the device keeps, which the outbox sends in the background, gets no sign.

## How a photo gets from the phone to the page

```mermaid
sequenceDiagram
    actor Cook
    participant Editor as Editor (Blazor)
    participant Outbox
    participant Script as js/photo.js
    participant API as PUT /api/v1/recipes/{id}/photos/{kind}
    participant Disk as ~/app/data/photos
    participant DB as RecipePhotos

    Cook->>Script: Picks a file
    Script->>Script: Decodes it upright, scales to 1600 px and 320 px, JPEG quality steps, strips metadata
    Script-->>Editor: Handle, blob preview, size
    Cook->>Editor: Next / Save
    Editor->>Script: keep(handle, key), for a dish photo
    Editor->>Editor: Saves the recipe first
    Outbox->>Script: restore(key), then upload(handle, url): dish photo
    Editor->>Script: upload(handle, url): package photo
    Script->>API: Bundle: length of the large JPEG, large JPEG, small JPEG
    API->>API: Rights, limit, JpegCheck on both
    API->>Disk: {name}.jpg and {name}-small.jpg, through .tmp
    API->>DB: Row for (recipe, kind) with the new name
    API-->>Script: 200 and the photo's name and sizes
```

What the server does with the upload, the box photo from Open Food Facts, the files and the sweep: [Photos on the server](photos-server.md).

### In the browser

`wwwroot/js/photo.js` does the work that .NET can't: it decodes the file through an `<img>`, which draws a photo upright by its orientation tag in every browser the app supports, and scales it on a canvas. The large version has its longer edge at most 1600 px and at most 800 KiB; the small one 320 px and 120 KiB. The JPEG quality steps down from 0.85 to 0.35, and when even that is too large, the picture shrinks by 15% and the steps run again. The encode uses `canvas.toDataURL` and the script turns the text into bytes itself, because `canvas.toBlob` in Chromium encodes only when the page is idle and could hold the wait for seconds. A transparent PNG gets a white background. The script then keeps only the segments the server accepts (the tables, the restart interval, the frame and scan headers, and a JFIF header) and drops the rest, so Exif, GPS, a colour profile and a comment never leave the phone. A file the browser can't decode gives "This photo can't be read".

The bytes stay in JavaScript: `RecipeEditor` holds a handle per slot (`PhotoSlot`), and the preview is a `blob:` address. The module loads when page 1 opens (`PhotoScript.LoadAsync`), or when a kept dish photo is shown, sent or deleted, so a start on another page with none kept loads nothing of it ([Fast start](../fast-start.md), rule 7). The file input sits inside the label that looks like the button or the tile, so the keyboard and a screen reader reach it.

Photo keeps, sends and product-photo calls capture the draft and the slot's `Generation`. After an await, `RecipeEditor.HoldsDraft` and `PhotoSlot.IsCurrent(generation)` must still hold before the continuation changes a slot, sends another photo, refreshes or shows a message. The same draft stays valid across `KeptAs`, `FollowSent` and `Saved`; each later call resolves its id again. Kept-photo preview and removal are separate. A stale call's server effect still stands.

## The list on the device

The list kept in `localStorage` for the first render (`RecipeListText`) has an 8th field with the photo's name (its version is `v9`; [Sorting](sorting.md) adds four more fields, [Translations](translations.md) two, [Loading](loading.md) the dish photo's name and size, [Seasons](seasons.md) one, [Ratings](ratings.md) the rating average and count and [More filters](more-filters.md) the style, the spice level and the source). A list saved by an older app has another version and is read as no list, so the start screen asks the API once. The card's `<img>` uses the small file by name (`/api/v1/recipes/{id}/photos/{name}/small`), so the service worker (the [kept photos](#kept-for-offline-use)) or else the browser's own cache serves it on the next start. It has `width` and `height`, so the card does not move when the image arrives, and `loading="lazy"` and `decoding="async"`, so a card below the screen loads no image and the first render does not wait for one.

## Kept for offline use

The device keeps the small and the large file of the photos of the recipes on the start screen, in the Cache API, and the service worker answers a GET of a photo from there first, so the cards and the recipe page show them with no connection. What is kept, when, and what a full disk does: [Offline recipes](offline-recipes.md#photos).

## Security and privacy

- **Rights:** a draft's photo is the author's, a published recipe's photo is every member's, and only the author and the admin change one. A shared page serves a photo only for a published recipe with a running link, under `/r/{code}/photo/{name}[/small]`.
- **The shared photos have no cache:** `Cache-Control: no-store`, so a stopped link stops serving at once. They count against the same per-client hourly limit as the page (120 page views an hour, and 20 unknown codes an hour): a page with 2 photos uses 3 of the 120.
- **How long a removed photo stays:** its files stay on the server about 30 days (the sweep marks them within a day, then deletes them 30 days later; longer when no row names any photo, see [the sweep](photos-server.md#storage-and-the-sweep)), and then up to about 30 more days in the home server's `copies/photos`, or longer when the server has no photo left at all ([Backups](backups.md#the-photos)). The same holds for the photos of a draft that a deleted account took with it.
- **Metadata:** the browser strips it before sending, and the server refuses a JPEG that still has any. A photo's Exif and GPS never reach the disk. A photo from OFF is stripped on the server first.
- **A member's photos stay in the browser's own cache after sign-out:** their answer has `Cache-Control: private, max-age=31536000, immutable` (every other API answer is `no-store`), so the list's cards load from the device. [Signing out](accounts.md#the-app) forgets the member's data kept by the app, among it the [kept photos](#kept-for-offline-use), and the server's answers to sign-out and leaving send `Clear-Site-Data: "cache"`, which has the browser empty that HTTP cache too. After a session that ends another way (a 401), the cache stays. A draft's photo is there too, under its random 22-character name, so another person on the same browser profile can't find it without the name.
- **The content security policy** of `/app` allows `img-src 'self' blob:`, for the editor's preview. No other policy allows `blob:`. See [Security headers](security-headers.md).
- **Logging:** a log line names the recipe's id and the action, and the broken rule. It never has a photo's name, bytes or a share code ([Logging](logging.md)).

## Tests

- `tests/RSipe.Lib.Tests/Photos/`: `JpegCheck` with synthetic JPEGs (each rule, each marker), the bundle and the paths. `tests/RSipe.Lib.Tests/Text/RandomNameTests.cs`: the random name and its shape check. `RecipeListTextTests` covers the list text. Segments that are not allowed (an unknown marker, an APP0 that is not JFIF) break the `Metadata` rule.
- `tests/RSipe.App.Tests/PhotoApiTests.cs`: the stored versions, the version and the content stamp staying right, the removal with a source change, the cascade and the list's photo name. `tests/RSipe.App.Tests/PhotoUploadApiTests.cs`: the rights table, the limit and `Retry-After`, every rule, the log lines and the sweep service (the rows it reads). Both use `Support/PhotoApiBase.cs`. `PhotoFilesTests.cs`: the files and the sweep with fake times. `PhotoFailureTests.cs`: an upload whose row can't be saved (its files go, the error stays), two first uploads at once, and a sweep that fails (logged, not thrown). `PhotoLimitsScriptTests.cs`: the limits in `photo.js` equal `PhotoLimits`. `RequestBodyTests.cs`: the body reader of uploads and client errors. `ResourceFileTests.cs`: the notices after a save say the recipe is saved. `SharePhotoTests.cs`: the shared page, the preview and the limits. `SecurityTests.cs`: the policy. `PhotoSlotTests.cs`: the editor's state of a photo (pick, remove, what waits for the save, the pick's generation and the wait). `EditorLateAnswerTests.cs`: delayed keep, send and product-photo answers after a newer draft or pick and across valid id transitions, asserting slot state, next send, refresh and message. `PhotoFieldMarkupTests.cs` and `EditorPhotoBusyMarkupTests.cs`: the wait's block, the stop button, the save buttons that stay off and the sending line.
- `tests/js/photo.test.mjs`: the scaling, the quality steps, the metadata strip, the bundle and the upload call, with fakes for the browser. The canvas and the orientation tag are checked in the browser with Playwright.
- The kept photos: `PhotoCopyPlanTests` and `tests/js/copies.test.mjs`, see [Offline recipes](offline-recipes.md#tests).
- `deploy/tests/test-backup-photos.sh`: the photo backup.

## Files

- The files of the upload, the storage and the sweep are in [Photos on the server](photos-server.md#files)
- `src/RSipe.Lib/Photos/` (`JpegCheck.cs`, `JpegStrip.cs`, `PhotoBundle.cs`, `PhotoLimits.cs`, `PhotoPaths.cs`, `PhotoInfo.cs`, `PhotoKind.cs`, `PhotoRule.cs`)
- `src/RSipe.Lib/Recipes/RecipeDetails.cs`, `RecipeSummary.cs`, `RecipeListText.cs`
- `src/RSipe.App/Recipes/RecipeOrchestrator.cs` (with `RecipeOrchestrator.List.cs`, `.Lines.cs` and `.Save.cs`), `src/RSipe.App/Sharing/ShareOrchestrator.cs`, `SharePageRenderer.cs`, `ShareOpenResult.cs`, `src/RSipe.App/wwwroot/css/share.css`
- `src/RSipe.App/Security/SecurityHeadersMiddleware.cs`
- `src/RSipe.Client/wwwroot/js/photo.js`, `src/RSipe.Client/Services/PhotoScript.cs`, `PhotoSlot.cs`, `RecipeEditor.cs`, `RecipeApi.cs`
- The kept photos: `src/RSipe.Client/wwwroot/js/copies.js`, `src/RSipe.Client/wwwroot/service-worker.published.js`, `src/RSipe.Client/Services/PhotoCopyPlan.cs`
- `src/RSipe.Client/Components/PhotoField.razor`, `PhotoTile.razor` (the empty field's tile, shared with the import), `EditorNotices.razor`, `SourceBadge.razor`, `src/RSipe.Client/Pages/Editor/`, `RecipePage.razor`, `RecipeList.razor`
- `src/RSipe.Client/wwwroot/css/page-top-and-buttons.css` (the recipe page's photo), `src/RSipe.Client/wwwroot/css/share-dialog-and-recipe-list.css` (the cards' photos and the photo tile), `print.css`
- `deploy/rsipe-com-backup-send.sh`, `deploy/rsipe-com-backup-pull.sh`
