# Recipe import

A member can start a recipe from one to three photos, from pasted text or from a link. "Import" on the first page of a new recipe, at the end of the top row (in Dutch "Import."), opens `/app/recipes/import`, which has three tabs: Photo, Text and Link, in that order, and the page opens on Photo. The "Scan" button of the [barcode scan](barcode-scan.md) sits in its top row. The edit page of an existing recipe has no Import button, and the recipe list has none either. A link import opens in the [editor](recipe-editor.md#the-editor) as a new draft that the author checks, changes and publishes; a photo or text import becomes a card on Home that opens as that draft when its read is done ([Photo import](photo-import.md), [Import jobs](import-jobs.md)). Nothing is saved until the author presses Next, as with a recipe typed by hand.

- **Photo:** one to three photos of one recipe, shrunk in the browser and read by an AI on the server in the background ([Photo import](photo-import.md)).
- **Text:** the pasted text goes to the AI on the server as a job, with or without headings ([Import jobs](import-jobs.md)). When no job is made (no key set up, over the daily limit, no connection, no answer), the browser parser reads the text on the device, and the draft's banner says to check it well; with no key set up, or a key Mistral refuses, the parser reads it with no message. When a job was made and its read fails, the server's parser read the text at once and its recipe opens as the draft, with the same banner (not for a refused key).
- **Link:** the server fetches the page and reads the recipe data in it (the `Recipe` JSON-LD that most recipe sites publish).

**Without a connection** only the Text tab works, and the page opens on it. The parser reads the text on the device with the [kept ingredient list](offline-drafts.md#the-ingredient-list) and the banner of an unavailable AI; a save keeps the draft on the device ([Offline drafts](offline-drafts.md)). The Link and Photo panels show "This needs a connection." ([Connection state](connection.md#server-only-pages)) and their Import button is off; what was typed there stays. A device that never got the ingredient list shows the same sentence under the button.

The import is metric. A US amount in the source (cups, ounces, pounds, a stick of butter, °F) becomes grams, millilitres or °C while importing; a US amount in a note, such as `1 (14 oz) can tomatoes`, stays as written. The unit list gets no new unit.

## What the user sees

```mermaid
block-beta
    columns 1
    top["‹ Back (to New recipe, with what was typed there still in place) · Import"]
    lang["Language of the recipe: [ Dutch ] [ Auto ] [ English ]"]
    tabs["[ Photo ] [ Text ] [ Link ]"]
    field["Photos of one recipe  (i)  (the (i) opens how it works)"]
    action["Import"]
    error["Error line, with an icon, read out when it appears"]
```

- **Tabs:** Photo, Text and Link, in that order, and the page opens on Photo, with the tab pattern: the arrow keys (round the ends), Home and End move between them, only the chosen tab is in the tab order, and a tab is at least 44 px tall. The error goes away when the tab changes. The tabs are the shared `Tabs` component, which the [Prep ahead](prep-ahead.md) tabs use too.
- **One label and one (i) per tab:** the open tab shows one short label ("Link to the recipe", "Recipe text", "Photos of one recipe") with an (i) button at the right end of the label row. The (i) opens that tab's detail under the label and above the field: how the import works there, what Auto does there, and that the editor can change the language. The (i) is `InfoButton`, the same as on the [nutrition block](nutrition.md) (44 × 44 px round, filled while open, `aria-expanded` and `aria-controls`, named "How it works"), and starts closed. No hint line is in plain sight.
- **Link tab:** one field with a "Paste" button that fills it from the clipboard; when the browser refuses, or the clipboard holds no text, a line under it says so (`LinkField`). **Text tab:** a text box of up to 20,000 characters. **Photo tab:** a tile that is the label of a hidden file input ("Add photos", "Up to 3 pages"); each pick adds its pages as thumbnails in page order, each with its page number and a Remove button, and while fewer than 3 an "Add page" tile follows ([Photo import](photo-import.md#what-the-user-sees)). One Import button serves all three tabs, under the open panel. Each tab needs a value first: an empty field shows an error and sends nothing.
- **Language:** one switch above the tabs, under the title row, as on page 1 of the editor: "Language of the recipe" with the three parts Dutch | Auto | English in one rounded pill (`.lang-switch`, real radio buttons, so the arrow keys work). Auto is the default, has no flag and holds null; Dutch and English keep their flags. Auto follows one rule on every tab: the language the page (`inLanguage`) or the AI gives, else a guess from the text (`RecipeLanguages.Guess`), else the app's language. Each tab's (i) says it in short. A picked language overrides the result: for a link on the draft the editor opens, for a photo it rides as the `X-RSipe-Language` header into the job, for a text in the request body into the job (and on the draft when no job was made) ([Import jobs](import-jobs.md#how-an-import-job-works)). The editor shows the result on page 1 and can change it there.
- **While it works** the button says "Importing…" and is off, so a second press does nothing. Under the page the start screen's stirring pan shows with "Reading the recipe…" in a status region (`StirringPan`, [Loading](loading.md#the-import-wait)). A photo or text import answers at once and goes to Home; the wait shows for a link and for a text that no job was made for.
- **Then** the editor opens on page 1 (`/app/recipes/new`) with the recipe filled in, for a link and for a text read on the device. A photo or text job opens as that draft from its card on Home. An import replaces what was typed on the page before.
  - A banner at the top of page 1, above the top row ("‹ Back", the title and "Import"), in the colours of the update banner (`ImportSummary`, `role="status"`): "Imported: 12 ingredients, 6 steps; 3 US amounts converted; 2 lines to check. Lines to check are marked on the ingredients page. Imported steps: put them in your own words before you publish." The count of lines to check falls as the author checks them. Anything cut to fit the save limits (lines, steps or text) adds "Some text was cut to fit." A text the parser read after the AI was not available (paused, over the daily limit, busy, a failed read, on the device or in the job) adds "Read without AI, so check it well." (not without a working key: see **Text** above). The notice sentence blocks nothing.
  - The banner has a close button (an X, 44 × 44 px). Closing it moves the focus to the "‹ Back" button (`BackLink.FocusAsync`). Once closed, it stays closed for that draft, also after page 2 or 3 and back (`RecipeDraft.ImportBannerClosed`); a new import shows it again. It shows on page 1 only, and the banner and the marks last while the editor holds the draft: a recipe opened again later through its edit page has none.
  - On page 2 a line the import could not read whole, read with a US pint, quart, gallon or fl oz, or whose ingredient the AI picked from the checked catalogue, shows "Check this line" under it (an icon and words, not colour alone). An AI pick also shows `In the recipe: "…"` (`In het recept: "…"`) with the original words, on the line and in its form. Saving the line clears the mark, the UK hint and the AI pick's original words; closing or reloading keeps them. The original words are never saved in the recipe, and the mark does not block publishing.
  - A line read with a US pint, quart, gallon or fl oz also shows the UK value under the mark, such as "Read as a US measure: pint. In the UK measure, that is 570 ml." (the UK value is that of the whole line's amount) (`ImportLineMark`, text from `ImportText.UkHint`). The line keeps the US amount; the hint goes with the mark when the line is saved and is never saved in the recipe. While the line's form is open, the same hint shows in the form right under Amount and Unit, with no mark (`IngredientForm`: `<p id="amount-uk-hint">`, named in the Amount field's `aria-describedby`); Close keeps the mark and the hint on the line, and Move up and Move down keep them ([record 18](../decisions/20261208-import-and-units.md#18-where-does-the-other-value-hint-show-while-the-line-is-edited)). The banner counts every marked line, including an AI pick, in "lines to check". [Rules](import-text.md).
- **Errors of the link tab**, each with its own text: not a web link; an address RSipe may not open; a site that refuses (any answer that is not a page, such as 403 or 500); a site that did not answer in time, could not be reached, or sent too many redirects; a page over 2 MB; a page with no recipe data; and "try again in n minutes" after the limit. Most of them end with "copy the recipe text and paste it", so the Text tab is always the way out.
- **Signed out:** the page shows the sign-in form, or "sign-in is coming" while the login is off, like the other pages. It shows as soon as the account is known to be signed out, and when a call answers 401.

## How a link import works

```mermaid
sequenceDiagram
    actor Cook
    participant Page as Import page (Blazor)
    participant API as /api/v1
    participant Site as Recipe site
    Cook->>Page: Import with a link
    par
        Page->>API: GET /ingredients
        Page->>API: GET /ingredients/grams-per-cup
        Page->>API: POST /import/link
    end
    API->>API: Limit of 30 an hour per member
    API->>API: Resolve the host, check the address and port
    API->>Site: GET (no cookies, at most 5 redirects, 10 s, 2 MB)
    Site-->>API: HTML
    API->>API: Read the Recipe JSON-LD
    API-->>Page: 200 recipe, or 400 with a reason
    Page->>Page: ImportDraftBuilder: lines, units, limits
    Page->>Page: RecipeEditor.StartImported, go to /recipes/new
```

The server only fetches and reads the JSON-LD. Everything else is in `RSipe.Lib.Import`, so the link import and the text import share it, and the browser runs it.

### The safe fetch

A member's link makes the server call another address, so the fetch is built not to be turned against the server or its network (SSRF).

- Only `http` and `https`, only ports 80 and 443, and a link of at most 500 characters (the save limit for a source link).
- `SocketsHttpHandler.ConnectCallback` resolves the host itself. It refuses the whole request when any resolved address is not public or is one of the machine's own, and it connects only to the addresses it checked, so a name that answers differently a second time (DNS rebinding) gains nothing. The check refuses the IPv4 ranges for loopback, private networks (10/8, 172.16/12, 192.168/16), link-local (the cloud metadata address 169.254.169.254 is in it), carrier-grade NAT, documentation, benchmarking, multicast and reserved space. Of IPv6, only global unicast (`2000::/3`) is public, without its special ranges (protocol assignments such as Teredo, documentation, 6to4). An IPv6 address that holds an IPv4 one (mapped or NAT64) is checked as that IPv4 address. A link with an address in it (`http://2130706433/`, `http://[::1]/`) is refused the same way.
- No automatic redirects. The importer follows at most 5 itself and checks each target like the first link: scheme, then the address at connect time.
- No cookies, no proxy, no credentials, and no `traceparent` header (`ActivityHeadersPropagator` is off), so a site gets no trace id of the app. HTTP/2 or HTTP/1.1 only: the version is pinned to 2.0 with `RequestVersionOrLower`, so HTTP/3 is never requested.
- At most 2 MB of body, read in pieces, and 10 s for the whole import, redirects included. The body is read in the charset of the `Content-Type` header, or when the header has none, in the one that a `<meta charset>` or `<meta http-equiv="Content-Type">` tag names in the first 1,024 bytes (as browsers read it). `windows-1252` and `iso-8859-1` are both read as windows-1252, as browsers do; a page with no charset, a UTF-16 label in a tag, or an unknown charset is read as UTF-8.
- The user agent is `RSipe/1.0 (+https://rsipe.com)`, so a site owner can see who asked and decide.
- Failures answer 400 with `{"recipe": null, "reason": "..."}`. The reasons are `BadLink`, `NotAllowed`, `Refused`, `Unreachable`, `TooBig` and `NoRecipe`. A caller that cancels is not an error.

`PublicAddress.MayConnect` is the address and port check, and `AddressCheck` is the delegate the importer takes, so tests can allow the loopback server they start (`PageServer`). The default check is the one in the app.

### The limit

A member may import 30 links an hour (`ImportEndpoints.LinksPerHour`, through `RequestLimits` (in `Hosting/`) with the key `import-link:{member id}`). The 31st gets 429 with `Retry-After`, and the page says how many minutes to wait. Photos and pasted text share a daily limit of their own, and one import counts once whatever its photo count or kind ([Import jobs](import-jobs.md#limits)). A text the parser reads ([Text](#what-the-user-sees)) costs no AI call, and stays in RSipe, only when no key is set up or the daily limit is used up; else it reached Mistral first and counted against that limit. When no answer arrives, the parser reads the text too, and the app cannot tell whether the call went out.

### What the JSON-LD reader accepts

`RecipeJsonLd` reads every `<script type="application/ld+json">` block and takes the first recipe it finds: a single object, an `@graph`, a top-level list, or a publisher given as a reference. It reads the name, description, yield (text, number or list), time (`totalTime`, else `prepTime` plus `cookTime`; ISO 8601, such as `PT1H30M`), the `publisher` as the source name (the author is not read), `inLanguage` (text, a `Language` object or a list: the first Dutch or English one), ingredients, and steps (plain strings, `HowToStep`, or `HowToSection` with the section name put in front of its first step). HTML entities and tags in the text are cleaned: a `br`, `p`, `li`, `ul`, `ol`, `div`, `section`, heading (`h1` to `h6`) or table row or cell tag ends a line, or is a space where the text is one line, so words on both sides of it stay apart. A block that is not valid JSON, or holds a broken character escape (half a surrogate pair), is skipped. A recipe with no ingredient and no step is not a recipe.

The description of the page is put in the draft's description (at most 2,000 characters). The source of the draft is "Website", with the page's address as the link and the site's name, or the host when the page gives no name.

## Reading text, and grams per cup

How a pasted text and an ingredient line are read, how a US amount becomes metric, the save limits and the grams per cup are on [Recipe import: reading text](import-text.md).

## Logging and telemetry

- One log event per link import: `Import link {Outcome} for host {Host}`, at Information, and at Warning for `NotAllowed`. The link, its path and its query are never logged, nor is anything from the page. Two more lines at Information: a body that is not a link in JSON, and a member over the limit.
- One span `import link` from its own `ActivitySource`, `RSipe.Import`, with the tags `url.scheme` and `server.address` only. The `System.Net.Http` instrumentation is not added, because its span carries the whole address, query included. `TelemetryExtensions` adds the source.
- A text the parser reads on the device has no server event. The log of a photo or an AI text read is in [Import jobs](import-jobs.md#logging).

## Settings

None for the link import; the Mistral settings of the AI import are in [The import reader](photo-import-reader.md#settings). The limits are fixed in code (`LinksPerHour`, `MaxBytes`, `MaxRedirects`, and a `TimeLimit` that only tests change). The browser's CSP stays `connect-src 'self'`: the browser only calls RSipe's own API, and the server makes the outside call.

## Files

- `src/RSipe.Lib/Import/` (`ImportedRecipe`, `ImportedLine`, `RecipeJsonLd`, `ImportPaths`, `LinkImportRequest`, `LinkImportAnswer`, `LinkImportReason`; the text and line parsers are in [Recipe import: reading text](import-text.md#files)), `src/RSipe.Lib/RSipeJsonContext.cs`, `src/RSipe.Lib/Http/LimitedRead.cs`
- `src/RSipe.App/Import/` (`PublicAddress`, `AddressCheck`, `LinkImporter`, `ImportEndpoints`; the AI import's files are in [Import jobs](import-jobs.md#files)), `src/RSipe.App/Recipes/RecipeOrchestrator.cs` (with its partial files `RecipeOrchestrator.List.cs`, `.Lines.cs` and `.Save.cs`), `src/RSipe.App/Program.cs`, `src/RSipe.App/Telemetry/TelemetryExtensions.cs`
- `src/RSipe.Client/Pages/ImportPage.razor`, `src/RSipe.Client/Components/LinkField.razor`, `src/RSipe.Client/Services/BrowserShare.cs` (`PasteAsync`), `src/RSipe.Client/wwwroot/js/app.js` (`rsipe.share.paste`), `src/RSipe.Client/Components/Tabs.razor`, `src/RSipe.Client/Components/StirringPan.razor`, `src/RSipe.Client/Pages/Editor/EditBasics.razor` (the Import button and the banner), `src/RSipe.Client/Pages/Editor/` (the line mark)
- `src/RSipe.Client/Components/` (`ImportSummary.razor`, `ImportLineMark.razor`, `ImportText.cs`, `LanguageChoice.razor`, `LanguageFlag.razor`, `PhotoTile.razor`, `InfoButton.razor`), `src/RSipe.Client/Services/` (`ImportApi.cs`, `ImportDraftMapper.cs`, `RecipeEditor.cs`, `RecipeDraft.cs`, `LineDraft.cs`, `StoredForm.cs`, `PhotoScript.cs`)
- `src/RSipe.Client/Resources/ImportStrings.resx`, `ImportStrings.nl.resx`, `ImportStrings.cs`; `src/RSipe.Client/wwwroot/css/editor-fields-and-notices.css` (the "Import" block, the language switch and the shared `.info-button`), `src/RSipe.Client/wwwroot/css/share-dialog-and-recipe-list.css` (the photo tile and pages)
- `tests/RSipe.Lib.Tests/Import/`, `tests/RSipe.App.Tests/` (`LinkImporterTests`, `ImportApiTests`, `PublicAddressTests`, `ImportClientTests`, `ImportPageMarkupTests`, `OfflineActionsMarkupTests`, `LineDraftTests`, `Support/PageServer.cs`), `tests/js/photo.test.mjs` (the photo list)
