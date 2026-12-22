# Photos

A recipe can have one photo of the dish, and a recipe from a product can also have a photo of the box. The author adds them in the editor. They show on the recipe page, as a small square on the list card, and on the shared page, and the shared page's link preview uses one. Requirements: the dish photo feature's R1 to R15.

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

A dish photo is kept on the device at the save and sent from there, so a lost connection, an ended session or a closed app does not lose it ([Offline drafts](offline-drafts.md#a-dish-photo)); the page does not wait for it. When a package photo call or a removal fails, or a dish photo the browser can't keep, the recipe stays saved, the page stays, and a notice says so with "Try again". "Try again" sends the photo again (a second tap while it sends does nothing); then the author presses Next, Save or Publish again. A photo the server refuses on such a call ("The recipe is saved, but the server refused its photo. Pick another photo and save again.") is dropped, and "Try again" shows only when another photo still waits. A 429 there says the author sent many photos in the last hour. A kept dish photo that is refused or limited behaves as [Offline drafts](offline-drafts.md#a-dish-photo) says.

When the author changes the source from Product to another kind, the "Package photo" field hides, with the note "The package photo is removed when you save". The save then removes the box photo.

While the field is off (a save or delete runs, or for the box photo the server is unreachable; the dish field stays on without a connection, only removing a saved photo is off) it keeps the keyboard focus ([Focus rings](focus-and-long-press.md#a-control-that-is-off-during-its-call)). After the first pick or a removal, when nothing else has the focus, it moves to the control that takes its place ([Focus when a control is replaced](focus-and-long-press.md#focus-when-a-control-is-replaced)).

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

### In the browser

`wwwroot/js/photo.js` does the work that .NET can't: it decodes the file through an `<img>`, which draws a photo upright by its orientation tag in every browser the app supports, and scales it on a canvas. The large version has its longer edge at most 1600 px and at most 800 KiB; the small one 320 px and 120 KiB. The JPEG quality steps down from 0.85 to 0.35, and when even that is too large, the picture shrinks by 15% and the steps run again. A transparent PNG gets a white background. The script then keeps only the segments the server accepts (the tables, the restart interval, the frame and scan headers, and a JFIF header) and drops the rest, so Exif, GPS, a colour profile and a comment never leave the phone. A file the browser can't decode gives "This photo can't be read".

The bytes stay in JavaScript: `RecipeEditor` holds a handle per slot (`PhotoSlot`), and the preview is a `blob:` address. The module loads when page 1 opens (`PhotoScript.LoadAsync`), or when a kept dish photo is shown, sent or deleted, so a start on another page with none kept loads nothing of it ([Fast start](../fast-start.md), rule 7). The file input sits inside the label that looks like the button or the tile, so the keyboard and a screen reader reach it.

### On the server

The upload body is a bundle with the content type `application/vnd.rsipe.photo`: four bytes (big-endian) with the large JPEG's length, the large JPEG, then the small one. A cross-site form can't send that type without a CORS preflight, which the app does not answer, so the route needs no extra anti-forgery step. `PUT` answers 415 for any other content type.

Before the orchestrator, the endpoint answers 404 for a kind that is not `dish` or `box`, 415 for another content type, and 400 (`Bytes`) for a body over the size limit. Then `PhotoOrchestrator.PutAsync` checks, in this order:

1. The recipe: 404 for an unknown recipe or someone else's draft, 403 for a recipe that is not the caller's.
2. The limit: 30 uploads per member per hour (`RequestLimits` in `Hosting/`), 429 with `Retry-After`.
3. The bundle and both JPEGs (`JpegCheck` in `RSipe.Lib`, no image library): the bytes are a whole JPEG that starts with SOI and ends with EOI, with one baseline, extended sequential or progressive frame, and no segment but the quantization and Huffman tables, a restart interval, the scan header and a JFIF header (so no APP1 to APP15, no comment and no unknown marker). The frame's longer edge is at most 1600 px (320 px for the small one) and its size at most 800 KiB (120 KiB). A break gives 400 with the validation problem body of the recipe API, `{"errors": {"photo": ["{rule}"]}}`; the rules are `Body`, `NotJpeg`, `Metadata`, `Dimensions` and `Bytes`.
4. A box photo needs a Product source: `NeedsProduct`.

The files are written first, the row after, so a row never names a missing file. A replaced or removed photo keeps its files; the sweep deletes them later. `DELETE` on the same route removes the row (204, also when there is none). A photo call leaves the recipe's `version` alone and raises its `contentStamp` by one, in the same transaction as the row (a remove that finds no photo raises nothing). SQLite starts the transaction with `BEGIN IMMEDIATE`, so two first uploads of one kind at once do not both add the row: the second waits, finds it and replaces it.

`GET /api/v1/recipes/{id}/photos/{name}` and `.../{name}/small` return the file for a member who may read the recipe, with `Cache-Control: private, max-age=31536000, immutable`: a new photo has a new name, so a cached image is never stale. A name that is not the recipe's current photo gives 404.

### Box photo from Open Food Facts

A product recipe that has a barcode ([Barcode scan](barcode-scan.md)) can take its box photo from Open Food Facts (OFF): the editor calls `POST /api/v1/recipes/{id}/photos/box/product` after the save, and `PhotoOrchestrator.PutFromProductAsync` does the work. The answer is 404 for an unknown recipe or someone else's draft, 403 for another author, and 400 (`NeedsProduct`, `NoBarcode`) for a recipe that is not a product recipe with a barcode. A recipe that has a box photo gets that photo back and nothing is downloaded. Otherwise the call counts as an upload for the member's hourly limit, the server asks OFF for the box (through the lookup cache and the limit on all calls to OFF), downloads the large and the small picture from OFF's image host only, copies each with only the segments `JpegCheck` accepts (`JpegStrip`, since OFF's files may hold Exif), and runs the same checks and the same storing as an upload. No picture, or OFF down, answers 404 (`NoProductPhoto`). The row has `FromOpenFoodFacts` set, `PhotoInfo.FromOpenFoodFacts` carries it, and the recipe page and the share page show "Photo: Open Food Facts contributors, CC BY-SA" while it is set. A photo the author uploads later sets it to false.

### Storage and the sweep

```mermaid
flowchart LR
    Upload["Upload"] --> Files["~/app/data/photos<br/>{name}.jpg, {name}-small.jpg"]
    Upload --> Row["RecipePhotos row<br/>names the files"]
    Row -. "row replaced or deleted<br/>(also with the recipe)" .-> Orphan["Files nothing names"]
    Orphan --> Marker["Sweep puts {name}.orphan"]
    Marker -- "30 days later" --> Gone["Files and marker deleted"]
```

- **Where:** the `Photos:Folder` setting, else a `photos` folder next to the SQLite file (`PhotoSetup`). On the server that is `~/app/data/photos`, inside the folder the unit may write to (`ReadWritePaths`), so the unit needs no change.
- **Names:** 22 random base64url characters (128 bits) per photo, so a name can't be guessed. The files are `{name}.jpg` and `{name}-small.jpg`, written to a `.tmp` file and moved into place, so a `.jpg` is never half written.
- **The table:** `RecipePhotos` has one row per recipe and kind (a unique index on `(RecipeId, Kind)`), cascades when the recipe is deleted, and has a unique index on `FileName`. The migration `AddRecipePhotos` only adds the table.
- **The sweep:** `PhotoSweepService` runs 5 minutes after the app starts and then every day (`DailySweepService`, a `PeriodicService`, is the base of the view, week meal and import job sweeps too: each class only says what one sweep does and logs its own failure). A `.jpg` that no row names gets an empty `{name}.orphan` marker at first sight; 30 days after the marker the files and the marker are deleted. Temporary files older than a day are deleted too. The sweep does nothing, and logs a warning, when no row names a photo while the folder holds some: a lost or emptied table must not take the files along, so after every photo was removed on purpose the files stay until a new photo arrives. The 30 days match the nightly copies of the database: a copy from 30 days ago finds its photos, on the server or in [the backup](backups.md#the-photos).

## The list on the device

The list kept in `localStorage` for the first render (`RecipeListText`) has an 8th field with the photo's name (its version is `v7`, [Pins and views](pins-and-views.md) adds four more fields, [Translations](translations.md) two, [Loading](loading.md) the dish photo's name and size and [Seasons](seasons.md) one). A list saved by an older app has another version and is read as no list, as a version change does today, so the start screen asks the API once. The card's `<img>` uses the small file by name (`/api/v1/recipes/{id}/photos/{name}/small`), so the service worker (the [kept photos](#kept-for-offline-use)) or else the browser's own cache serves it on the next start. It has `width` and `height`, so the card does not move when the image arrives, and `loading="lazy"` and `decoding="async"`, so a card below the screen loads no image and the first render does not wait for one.

## Kept for offline use

The device keeps the small and the large file of the photos of the recipes on the start screen, in the Cache API, and the service worker answers a GET of a photo from there first, so the cards and the recipe page show them with no connection. What is kept, when, and what a full disk does: [Offline recipes](offline-recipes.md#photos).

## Security and privacy

- **Rights:** a draft's photo is the author's, a published recipe's photo is every member's, and only the author changes one. A shared page serves a photo only for a published recipe with a running link, under `/r/{code}/photo/{name}[/small]`.
- **The shared photos have no cache:** `Cache-Control: no-store`, so a stopped link stops serving at once. They count against the same per-client hourly limit as the page (120 page views an hour, and 20 unknown codes an hour): a page with 2 photos uses 3 of the 120.
- **How long a removed photo stays:** its files stay on the server about 30 days (the sweep marks them within a day, then deletes them 30 days later; longer when no row names any photo, see the sweep above), and then up to about 30 more days in {home-server}'s `copies/photos`, or longer when the server has no photo left at all ([Backups](backups.md#the-photos)). The same holds for the photos of a draft that a deleted account took with it.
- **Metadata:** the browser strips it before sending, and the server refuses a JPEG that still has any. A photo's Exif and GPS never reach the disk. A photo from OFF is stripped on the server first.
- **A member's photos stay in the browser's own cache after sign-out:** their answer has `Cache-Control: private, max-age=31536000, immutable` (every other API answer is `no-store`), so the list's cards load from the device. [Signing out](accounts.md#the-app) forgets the member's data kept by the app, among it the [kept photos](#kept-for-offline-use), but not the browser's own HTTP cache. A draft's photo is there too, under its random 22-character name, so another person on the same browser profile can't find it without the name.
- **The content security policy** of `/app` allows `img-src 'self' blob:`, for the editor's preview. No other policy allows `blob:`. See [Security headers](security-headers.md).
- **Logging:** a log line names the recipe's id and the action, and the broken rule. It never has a photo's name, bytes or a share code ([Logging](logging.md)).

## Tests

- `tests/RSipe.Lib.Tests/Photos/`: `JpegCheck` with synthetic JPEGs (each rule, each marker), the bundle and the paths. `tests/RSipe.Lib.Tests/Text/RandomNameTests.cs`: the random name and its shape check. `RecipeListTextTests` covers the list text. Segments that are not allowed (an unknown marker, an APP0 that is not JFIF) break the `Metadata` rule.
- `tests/RSipe.App.Tests/PhotoApiTests.cs`: the stored versions, the version and the content stamp staying right, the removal with a source change, the cascade and the list's photo name. `tests/RSipe.App.Tests/PhotoUploadApiTests.cs`: the rights table, the limit and `Retry-After`, every rule, the log lines and the sweep service (the rows it reads). Both use `Support/PhotoApiBase.cs`. `PhotoFilesTests.cs`: the files and the sweep with fake times. `PhotoFailureTests.cs`: an upload whose row can't be saved (its files go, the error stays), two first uploads at once, and a sweep that fails (logged, not thrown). `PhotoLimitsScriptTests.cs`: the limits in `photo.js` equal `PhotoLimits`. `RequestBodyTests.cs`: the body reader of uploads and client errors. `ResourceFileTests.cs`: the notices after a save say the recipe is saved. `SharePhotoTests.cs`: the shared page, the preview and the limits. `SecurityTests.cs`: the policy. `PhotoSlotTests.cs`: the editor's state of a photo (pick, remove, what waits for the save).
- `tests/js/photo.test.mjs`: the scaling, the quality steps, the metadata strip, the bundle and the upload call, with fakes for the browser. The canvas and the orientation tag are checked in the browser with Playwright.
- The kept photos: `PhotoCopyPlanTests` and `tests/js/copies.test.mjs`, see [Offline recipes](offline-recipes.md#tests).
- `deploy/tests/test-backup-photos.sh`: the photo backup.

## Files

- `src/RSipe.Lib/Text/RandomName.cs` (a photo's name, and the share code)
- `src/RSipe.Lib/Photos/` (`JpegCheck.cs`, `JpegStrip.cs`, `PhotoBundle.cs`, `PhotoLimits.cs`, `PhotoPaths.cs`, `PhotoInfo.cs`, `PhotoKind.cs`, `PhotoRule.cs`)
- `src/RSipe.Lib/Recipes/RecipeDetails.cs`, `RecipeSummary.cs`, `RecipeListText.cs`
- `src/RSipe.DAL/Entities/RecipePhoto.cs`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Migrations/20261211184100_AddRecipePhotos.cs`
- `src/RSipe.App/Photos/` (`PhotoEndpoints.cs`, `PhotoOrchestrator.cs`, `PhotoFiles.cs`, `PhotoSweepService.cs`, `PhotoSetup.cs`, `PhotoOutcome.cs`, `PhotoResult.cs`), `src/RSipe.App/Hosting/DailySweepService.cs` (the base of the daily sweeps) on `PeriodicService.cs` (the delay and the repeat), `src/RSipe.App/Hosting/RequestBody.cs` (reads an upload up to its limit), `src/RSipe.App/Recipes/ContentStampExtensions.cs` (raises the stamp), `src/RSipe.App/Telemetry/SecretPaths.cs` (the photo routes in traces)
- `src/RSipe.App/Recipes/RecipeOrchestrator.cs` (with `RecipeOrchestrator.List.cs`, `.Lines.cs` and `.Save.cs`), `src/RSipe.App/Sharing/ShareOrchestrator.cs`, `SharePageRenderer.cs`, `ShareOpenResult.cs`, `src/RSipe.App/wwwroot/css/share.css`
- `src/RSipe.App/Security/SecurityHeadersMiddleware.cs`
- `src/RSipe.Client/wwwroot/js/photo.js`, `src/RSipe.Client/Services/PhotoScript.cs`, `PhotoSlot.cs`, `RecipeEditor.cs`, `RecipeApi.cs`
- The kept photos: `src/RSipe.Client/wwwroot/js/copies.js`, `src/RSipe.Client/wwwroot/service-worker.published.js`, `src/RSipe.Client/Services/PhotoCopyPlan.cs`
- `src/RSipe.Client/Components/PhotoField.razor`, `PhotoTile.razor` (the empty field's tile, shared with the import), `EditorNotices.razor`, `SourceBadge.razor`, `src/RSipe.Client/Pages/Editor/`, `RecipePage.razor`, `RecipeList.razor`
- `src/RSipe.Client/wwwroot/css/page-top-and-buttons.css` (the recipe page's photo), `src/RSipe.Client/wwwroot/css/share-dialog-and-recipe-list.css` (the cards' photos and the photo tile), `print.css`
- `deploy/rsipe-com-backup-send.sh`, `deploy/rsipe-com-backup-pull.sh`
