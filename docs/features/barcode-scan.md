# Barcode scan

A cook scans the barcode of a box (a rice packet, a Knorr mix) and gets the box's page: its name, the cooking time every member shares, a timer for that time, and the recipes made with the box. In the editor, "Scan product" fills the brand and name of a product recipe and takes the box photo. Requirements: Barcode scan R1 to R20. Roel's decisions are in [the decision records](../decisions/20261215-barcode-scan.md).

## What the cook sees

- **New, then Import.** A "Scan" button on the Import page (`/app/recipes/import`) opens `/app/scan`, and Back there returns to Import. The page starts the camera and shows a field for the number under the barcode. A code that is read, or a number that is typed right, opens `/app/products/{barcode}`.
- **The box's page.** The name and brand from Open Food Facts (OFF), the allergens OFF lists (as "Open Food Facts: gluten, milk (not checked)", never as an RSipe label or warning), the shared cooking time with a Start button, a form to set or change the time ("Save time" shows a check mark and "Saved" for 2 seconds after a save, and a hidden status region says "Saved." until the next change, see [Save button](save-button.md)), and the published recipes with this barcode (a draft only for its author). The box's name arrives after the page, so a hidden status region says it, also when OFF does not know the box or is down. An answer for another barcode than the page's own (a look-up or a save) is ignored. The credit "Data: © Open Food Facts contributors" links to the box's page at OFF.
- **A box OFF does not know.** The page says so. The cook can still set a time, and may type a name for the box.
- **OFF down.** The page says the details are not available. The shared time and the recipes still show, and the cook may type a name.
- **The timer.** Start puts a row in the timers bar with the box's name. It pauses, stops and rings like a step timer, and a tap on the row opens the box's page ([Step timers](step-timers.md#box-timers)).
- **In the editor.** For a recipe whose source is a product, "Scan product" opens the scanner. A code fills the brand and the name (what the cook typed stays where OFF has nothing), keeps the barcode on the recipe, and, when the recipe is saved with no box photo of its own, takes OFF's front photo as the box photo. The ingredients stay as the cook made them: a scan never adds the box's own list ([record 1](../decisions/20261215-barcode-scan.md#1-what-should-a-scan-do-in-the-first-version), [record 2](../decisions/20261215-barcode-scan.md#2-where-do-the-ingredients-the-cook-adds-to-a-box-come-from)). "Remove" takes the barcode off and puts the focus on "Scan product".
- **A box photo from OFF** shows "Photo: Open Food Facts contributors, CC BY-SA" under the source line on the recipe page and on the share page. The credit links to the box's page at OFF, and "CC BY-SA" to that licence.
- **Offline.** The scan page and the box's page say "This needs a connection."

## The scan in the browser

`js/barcode.js` is an ES module that `Scanning/BarcodeScript.cs` imports when the scanner opens, so a start on another page loads nothing of it ([Fast start](../fast-start.md), rule 7). It reads EAN-13, EAN-8, UPC-A and UPC-E.

- **A browser whose `BarcodeDetector` reads EAN-13** (Chrome on Android) reads the video itself. Nothing else is downloaded.
- **Any other browser** loads the ZXing reader from `/scanner/` on rsipe.com on the first scan: `es/reader/index.js`, `es/share.js` and `zxing_reader.wasm`, from the npm package `zxing-wasm` 3.1.9 (MIT, with ZXing-cpp under Apache 2.0). The package's own default loads the wasm from a CDN, so the script gives it a `locateFile` that points into `/scanner/`. The files are served by the server's `MapStaticAssets` (brotli, and the browser's cache keeps them), are not in the service worker's file list, and are not part of the first download ([record 3](../decisions/20261215-barcode-scan.md#3-what-do-devices-without-the-built-in-reader-get)).
- The picture never leaves the device. Only the digits go to the server. Eight typed digits are an EAN-8 when the check digit fits; otherwise they are read as a UPC-E and expanded to its UPC-A.
- With no connection the script answers "offline" before it asks for the camera. A refused camera, no camera and a page that is not secure each give their own short text, and the number field stays.

`BarcodeScanner.razor` holds the camera, its Start and Stop, and the number field. The code is checked again in C# with `Barcode.TryNormalize` (8, 12 or 13 digits with a right check digit; a UPC-A gets a leading 0 to the 13-digit form OFF uses).

```mermaid
sequenceDiagram
    participant C as Cook
    participant B as Browser (barcode.js)
    participant S as RSipe server
    participant O as Open Food Facts
    C->>B: Scan
    B->>B: BarcodeDetector, or load /scanner (first time)
    B->>C: camera picture stays here
    B->>S: GET /api/v1/products/{barcode}
    S->>S: member limit, memory cache (1 day)
    S->>O: GET /api/v2/product/{barcode}.json (User-Agent RSipe/1.0)
    O-->>S: name, brand, allergens, photo address
    S-->>B: details, shared time, recipes
    C->>B: Start
    B->>B: product timer in the timers bar
```

## The server

`GET /api/v1/products/{barcode}` needs a signed-in member and JSON. It answers:

| Case | Answer |
|---|---|
| Not a barcode | 400 |
| Over the member's limit (20 a minute) | 429 with `Retry-After` |
| Known to OFF | `Found`, with name, brand, allergens (up to 20, each up to 40 characters), `HasPhoto` |
| Unknown to OFF | `Found` false |
| OFF down, slow or answering badly | `DetailsUnavailable` true |

In every case the answer holds the shared cooking time, the name a member typed, and the recipes. The recipes are the published ones and the member's own drafts (`RecipeVisibility.Visible`), up to 50, by name.

- **OFF** is asked by `OpenFoodFactsSource` in `src/RSipe.Providers.OpenFoodFacts`: one call for five fields, a 10 s limit, no redirects, no cookies, no proxy, an answer over 256 KiB refused, and text fields cleaned and cut. Its User-Agent is `RSipe/1.0 (+https://rsipe.com)`. All lookups together (not the photo downloads) stay at 80 a minute at most (`SourceCallsPerMinute`), under OFF's 100 reads a minute. A found or unknown answer is kept in memory for a day (1,000 boxes); a failure is not kept.
- **No OFF data is stored.** The tables hold only the barcode, the minutes and a name a member typed.
- **The app's logs and traces** never hold a barcode: the log lines name the outcome only, the request's span shows `/api/v1/products/{barcode}` (or `/app/products/{barcode}` for the page), and the Open Food Facts client has no request logging, as that would write the address ([Logging](logging.md#what-is-never-sent)). Apache's access log holds the path.

`PUT /api/v1/products/{barcode}/cooking-time` takes `{ "minutes": 1 to 600, "name": "…" }` and answers 204. Any member sets or changes it, the newest write wins, and no member is stored with it ([record 4](../decisions/20261215-barcode-scan.md#4-who-may-change-a-shared-cooking-time-and-is-it-named)). A member makes at most 60 changes an hour. The name is for a box without OFF's details (unknown, or OFF down): a name sent with a change replaces the stored one, and a change without a name keeps it. A wrong barcode, other minutes, and a name over 120 characters, with a control character or with a [link, email address or phone number](recipe-api.md#links-contact-details-and-invisible-characters) get 400. Invisible characters are taken out of the name.

## The box photo

`POST /api/v1/recipes/{id}/photos/box/product` (the author or, on a published recipe, the admin; product source, a barcode, JSON) takes the box photo from OFF when the recipe has none. The editor calls it after the recipe is saved. The server downloads the large and the small picture from OFF's image host only (https, no redirects, the size limits of an upload), keeps only the segments an upload accepts (`JpegStrip`, so no Exif, comment or colour profile survives), checks both with the upload rules, and stores them with `FromOpenFoodFacts` set. A recipe that has a box photo keeps it and nothing is downloaded. A box without a photo, or OFF down, answers 404 and the recipe stays as it is. Any other failure shows a message (after a 429 the upload limit's, else "Recipe saved, without the photo from Open Food Facts."), and the editor stays open once, like a failed upload, but only while the same draft and box-pick generation are current. A stale answer leaves the current draft and pick untouched, although its server effect stands. The call counts as an upload for the hourly limit. A photo the author uploads later clears `FromOpenFoodFacts`, and with it the credit ([Photos](photos-server.md#box-photo-from-open-food-facts)).

## Camera permission

`Permissions-Policy` has `camera=(self)` under `/app` and `camera=()` everywhere else, so the landing page and the share pages can never ask for it ([Security headers](security-headers.md)).

## Removing it

The code is in its own places: `src/RSipe.Client/Scanning/`, `js/barcode.js`, `css/scan.css`, `src/RSipe.App/wwwroot/scanner/`, `src/RSipe.App/Products/`, `src/RSipe.Lib/Products/` and `src/RSipe.Providers.OpenFoodFacts/`. The few hooks into the rest are the button on the Import page (`Pages/ImportPage.razor` and its two words in `Strings`), the timers bar row (`Layout/StepTimerBar.razor`), the box photo call (`PhotoOrchestrator`, `PhotoEndpoints` and `EditorPage`), the share page credit, the camera in `Permissions-Policy`, the barcode in `RecipeRules`, `RecipeSave` and `RecipeOrchestrator.Save.cs`, `FromOpenFoodFacts` on a photo, the credit under the source badge, the scan field in `Pages/Editor/EditBasics.razor`, `SourceBarcode` on a recipe, the box key of a timer (`TimerKey.Barcode`, `TimerText` version 3), the barcode routes in `src/RSipe.App/Telemetry/SecretPaths.cs` and the product columns of the migration `AddProductBarcodes`.

## Tests

- `tests/RSipe.Lib.Tests/Products/BarcodeTests.cs`: the check digit, the forms, the UPC-E rule.
- `tests/RSipe.App.Tests/ProductApiTests.cs`, `ProductTimeApiTests.cs`, `ProductPhotoApiTests.cs`, `ProductCacheTests.cs`, `OpenFoodFactsSourceTests.cs`, `ProductBarcodesMigrationTests.cs`: the API against a fake source (found, unknown, down, limits per member, recipes by barcode, the photo and its credit), two members saving a first time together (called on the orchestrator and held at the save by a barrier, so the overlap is certain), the source against fake answers, and the migration on a filled database.
- `tests/js/barcode.test.mjs`: the code that leaves the script, the reader choice and the camera states with fakes, and the real ZXing reading drawn EAN-13, EAN-8, UPC-A and UPC-E.
- By hand, on the published app: in a browser without `BarcodeDetector` the reader loads from `/scanner/` and only the app's own origin is asked; on Chrome for Android the scan page loads nothing from `/scanner/`; a live read of a printed barcode with the phone camera.
- `.github/scripts/tests/test-check-download-size.sh`: the budget, the reader's limit and the service worker's file list.

## Files

- `src/RSipe.Lib/Products/` (`Barcode.cs`, `ProductRules.cs`, `ProductPaths.cs`, `ProductDetails.cs`, `IProductSource.cs`, `OpenFoodFactsLinks.cs`), `src/RSipe.Lib/Photos/JpegStrip.cs`, `src/RSipe.Lib/Http/LimitedRead.cs`
- `src/RSipe.Providers.OpenFoodFacts/`
- `src/RSipe.App/Products/`, `src/RSipe.App/Photos/PhotoOrchestrator.cs`, `src/RSipe.App/Sharing/SharePageRenderer.cs`, `src/RSipe.App/Security/SecurityHeadersMiddleware.cs`, `src/RSipe.App/Telemetry/SecretPaths.cs`
- `src/RSipe.DAL/Entities/ProductTime.cs`, `src/RSipe.DAL/Migrations/20261215230135_AddProductBarcodes.cs`
- `src/RSipe.Client/Scanning/`, `src/RSipe.Client/wwwroot/js/barcode.js`, `src/RSipe.Client/wwwroot/css/scan.css`
- `src/RSipe.App/wwwroot/scanner/` (with `NOTICE.txt` and the license), `.github/scripts/check-download-size.sh`
