# Photos on the server

What the server does with a photo: the upload and its checks, the box photo it takes from Open Food Facts, where the files are kept and when they are deleted. What the author and a reader see is in [Photos](photos.md).

## On the server

The upload body is a bundle with the content type `application/vnd.rsipe.photo`: four bytes (big-endian) with the large JPEG's length, the large JPEG, then the small one. A cross-site form can't send that type without a CORS preflight, which the app does not answer, so the route needs no extra anti-forgery step. `PUT` answers 415 for any other content type.

Before the orchestrator, the endpoint answers 404 for a kind that is not `dish` or `box`, 415 for another content type, and 400 (`Bytes`) for a body over the size limit. Then `PhotoOrchestrator.PutAsync` checks, in this order:

1. The recipe: 404 for an unknown recipe or someone else's draft, 403 for a recipe that is not the caller's.
2. Room and limits, each 429 with `Retry-After`: at least 5 GiB free on the data disk, which the database needs (`PhotoOrchestrator.MinFreeBytes`; the next try is an hour later), then 30 uploads per member per hour and [60 a day](recipes.md#daily-limits) (`RequestLimits` in `Hosting/`).
3. The bundle and both JPEGs (`JpegCheck` in `RSipe.Lib`, no image library): the bytes are a whole JPEG that starts with SOI and ends with EOI, with one baseline, extended sequential or progressive frame, and no segment but the quantization and Huffman tables, a restart interval, the scan header and a JFIF header (so no APP1 to APP15, no comment and no unknown marker). The frame's longer edge is at most 1600 px (320 px for the small one) and its size at most 800 KiB (120 KiB). A break gives 400 with the validation problem body of the recipe API, `{"errors": {"photo": ["{rule}"]}}`; the rules are `Body`, `NotJpeg`, `Metadata`, `Dimensions` and `Bytes`.
4. A box photo needs a Product source: `NeedsProduct`.

The files are written first, the row after, so a row never names a missing file. A replaced or removed photo keeps its files; the sweep deletes them later. `DELETE` on the same route removes the row (204, also when there is none). A photo call leaves the recipe's `version` alone and raises its `contentStamp` by one, in the same transaction as the row (a remove that finds no photo raises nothing). SQLite starts the transaction with `BEGIN IMMEDIATE`, so two first uploads of one kind at once do not both add the row: the second waits, finds it and replaces it.

`GET /api/v1/recipes/{id}/photos/{name}` and `.../{name}/small` return the file for a member who may read the recipe, with `Cache-Control: private, max-age=31536000, immutable`: a new photo has a new name, so a cached image is never stale. A name that is not the recipe's current photo gives 404.

## Box photo from Open Food Facts

A product recipe that has a barcode ([Barcode scan](barcode-scan.md)) can take its box photo from Open Food Facts (OFF): the editor calls `POST /api/v1/recipes/{id}/photos/box/product` after the save, and `PhotoOrchestrator.PutFromProductAsync` does the work. The answer is 404 for an unknown recipe or someone else's draft, 403 for another member who is not the admin, and 400 (`NeedsProduct`, `NoBarcode`) for a recipe that is not a product recipe with a barcode. A recipe that has a box photo gets that photo back and nothing is downloaded. Otherwise the call is checked and counted as an upload (step 2), the server asks OFF for the box (through the lookup cache and the limit on all calls to OFF), downloads the large and the small picture from OFF's image host only, copies each with only the segments `JpegCheck` accepts (`JpegStrip`, since OFF's files may hold Exif), and runs the same checks and the same storing as an upload. No picture, or OFF down, answers 404 (`NoProductPhoto`). The row has `FromOpenFoodFacts` set, `PhotoInfo.FromOpenFoodFacts` carries it, and the recipe page and the share page show "Photo: Open Food Facts contributors, CC BY-SA" while it is set. A photo the author uploads later sets it to false.

## Storage and the sweep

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
- **The sweep:** `PhotoSweepService` runs 5 minutes after the app starts and then every day (`DailySweepService`, a `PeriodicService`, is the base of the view, week meal, cooked meal, import job and unused ingredient sweeps too: each class only says what one sweep does and logs its own failure). A `.jpg` that no row names gets an empty `{name}.orphan` marker at first sight; 30 days after the marker the files and the marker are deleted. Temporary files older than a day are deleted too. The sweep does nothing, and logs a warning, when no row names a photo while the folder holds some: a lost or emptied table must not take the files along, so after every photo was removed on purpose the files stay until a new photo arrives. The 30 days match the nightly copies of the database: a copy from 30 days ago finds its photos, on the server or in [the backup](backups.md#the-photos).

## Files

- The tests are in [Photos](photos.md#tests)
- `src/RSipe.Lib/Text/RandomName.cs` (a photo's name, and the share code)
- `src/RSipe.Lib/Photos/` (`JpegCheck.cs`, `JpegStrip.cs`, `PhotoBundle.cs`, `PhotoLimits.cs`, `PhotoPaths.cs`, `PhotoInfo.cs`, `PhotoKind.cs`, `PhotoRule.cs`)
- `src/RSipe.DAL/Entities/RecipePhoto.cs`, `src/RSipe.DAL/RSipeDbContext.cs`, `src/RSipe.DAL/Migrations/20261211184100_AddRecipePhotos.cs`
- `src/RSipe.App/Photos/` (`PhotoEndpoints.cs`, `PhotoOrchestrator.cs`, `PhotoFiles.cs`, `PhotoSweepService.cs`, `PhotoSetup.cs`, `FreeSpace.cs`, `PhotoOutcome.cs`, `PhotoResult.cs`), `src/RSipe.App/Hosting/DailySweepService.cs` (the base of the daily sweeps) on `PeriodicService.cs` (the delay and the repeat), `src/RSipe.App/Hosting/RequestBody.cs` (reads an upload up to its limit), `src/RSipe.App/Recipes/ContentStampExtensions.cs` (raises the stamp), `src/RSipe.App/Telemetry/SecretPaths.cs` (the photo routes in traces)
