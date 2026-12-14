# Recipe import

A member can start a recipe from a link or from pasted text. "Import" on the first page of a new recipe, at the end of the top row (in Dutch "Import."), opens `/app/recipes/import`, which has two tabs: Link and Text. The edit page of an existing recipe has no Import button, and the recipe list has none either. The result opens in the [editor](recipe-editor.md#the-editor) as a new draft that the author checks, changes and publishes. Nothing is saved until the author presses Next, as with a recipe typed by hand.

- **Link:** the server fetches the page and reads the recipe data in it (the `Recipe` JSON-LD that most recipe sites publish).
- **Text:** the browser reads the pasted text. The text never leaves the device. The page only asks the server for the ingredient catalogue and the grams per cup, as it does for a link too.

The import is metric. A US amount in the source (cups, ounces, pounds, a stick of butter, °F) becomes grams, millilitres or °C while importing; a US amount in a note, such as `1 (14 oz) can tomatoes`, stays as written. The unit list gets no new unit.

## What the user sees

```mermaid
block-beta
    columns 1
    top["‹ New (back button, with what was typed there still in place) · Import a recipe"]
    tabs["[ Link ] [ Text ]"]
    field["Link to the recipe: https://…  (Works with most recipe sites.)"]
    action["Import"]
    error["Error line, with an icon, read out when it appears"]
```

- **Tabs:** Link and Text, with the tab pattern: the arrow keys, Home and End move between them, only the chosen tab is in the tab order, and a tab is at least 44 px tall. The error goes away when the tab changes.
- **Link tab:** one field and the Import button. **Text tab:** a text box of up to 20,000 characters and the Import button. Both tabs need a value first: an empty field shows an error and sends nothing.
- **Language:** each tab asks "Language of the recipe": Automatic (the default), Dutch or English. Automatic takes the page's `inLanguage`, else guesses from the text (`RecipeLanguages.Guess`), else keeps the app's language. The editor shows the result on page 1.
- **While it works** the button says "Importing…" and is off, so a second press does nothing.
- **Then** the editor opens on page 1 (`/app/recipes/new`) with the recipe filled in. An import replaces what was typed on the page before.
  - A banner at the top of page 1, above the top row ("‹ Back", the title and "Import"), in the colours of the update banner (`ImportSummary`, `role="status"`): "Imported: 12 ingredients, 6 steps; 3 US amounts converted; 2 lines to check. Lines to check are marked on the ingredients page. Imported steps: put them in your own words before you publish." The count of lines to check falls as the author checks them. Anything cut to fit the save limits (lines, steps or text) adds "Some text was cut to fit." The last sentence blocks nothing.
  - The banner has a close button (an X, 44 × 44 px). Closing it moves the focus to the "‹ Back" button (`BackLink.FocusAsync`). Once closed, it stays closed for that draft, also after page 2 or 3 and back (`RecipeDraft.ImportBannerClosed`); a new import shows it again. It shows on page 1 only, and the banner and the marks last while the editor holds the draft: a recipe opened again later through its edit page has none.
  - On page 2 a line the import could not read whole shows "Check this line" under it (an icon and words, not colour alone). Saving the line in its form clears the mark.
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
    API->>API: Resolve the host, refuse a non-public address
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

- Only `http` and `https`, and a link of at most 500 characters (the save limit for a source link).
- `SocketsHttpHandler.ConnectCallback` resolves the host itself. It refuses the whole request when any resolved address is not public, and it connects only to the addresses it checked, so a name that answers differently a second time (DNS rebinding) gains nothing. The check refuses the IPv4 ranges for loopback, private networks (10/8, 172.16/12, 192.168/16), link-local (the cloud metadata address 169.254.169.254 is in it), carrier-grade NAT, documentation, benchmarking, multicast and reserved space, and the IPv6 loopback, unspecified, link-local, unique-local, multicast and documentation ranges. An IPv6 address that embeds an IPv4 one (mapped, NAT64, 6to4) is checked as that IPv4 address. IPv4-compatible (`::/96`) and Teredo (`2001::/32`) addresses are refused outright. A link with an address in it (`http://2130706433/`, `http://[::1]/`) is refused the same way.
- No automatic redirects. The importer follows at most 5 itself and checks each target like the first link: scheme, then the address at connect time.
- No cookies, no proxy, no credentials, and no `traceparent` header (`ActivityHeadersPropagator` is off), so a site gets no trace id of the app. HTTP/2 or HTTP/1.1 only: the version is pinned to 2.0 with `RequestVersionOrLower`, so HTTP/3 is never requested.
- At most 2 MB of body, read in pieces, and 10 s for the whole import, redirects included. The body is read in the page's charset; `windows-1252` and `iso-8859-1` are both read as windows-1252, as browsers do, and an unknown charset as UTF-8.
- The user agent is `RSipe/1.0 (+https://rsipe.com)`, so a site owner can see who asked and decide.
- Failures answer 400 with `{"recipe": null, "reason": "..."}`. The reasons are `BadLink`, `NotAllowed`, `Refused`, `Unreachable`, `TooBig` and `NoRecipe`. A caller that cancels is not an error.

`PublicAddress.IsPublic` is the address check, and `AddressCheck` is the delegate the importer takes, so tests can allow the loopback server they start (`PageServer`). The default check is the one in the app.

### The limit

A member may import 30 links an hour (`ImportEndpoints.LinksPerHour`, through `RequestLimits` (in `Hosting/`) with the key `import-link:{member id}`). The 31st gets 429 with `Retry-After`, and the page says how many minutes to wait. Text import has no limit: it costs the server nothing.

### What the JSON-LD reader accepts

`RecipeJsonLd` reads every `<script type="application/ld+json">` block and takes the first recipe it finds: a single object, an `@graph`, a top-level list, or a publisher given as a reference. It reads the name, description, yield (text, number or list), time (`totalTime`, else `prepTime` plus `cookTime`; ISO 8601, such as `PT1H30M`), the `publisher` as the source name (the author is not read), `inLanguage` (text, a `Language` object or a list: the first Dutch or English one), ingredients, and steps (plain strings, `HowToStep`, or `HowToSection` with the section name put in front of its first step). HTML entities and tags in the text are cleaned. A block that is not valid JSON is skipped. A recipe with no ingredient and no step is not a recipe.

The description of the page is put in the draft's description (at most 2,000 characters). The source of the draft is "Website", with the page's address as the link and the site's name, or the host when the page gives no name.

## How the text import reads text

`RecipeTextParser` looks for headings in Dutch and English: ingredients (`Ingrediënten`, `Ingredient`, `Ingredients`, `Benodigdheden`, `Boodschappen`, and the intro lines `You will need`, `What you need`, `Wat heb je nodig`, `Je hebt nodig`, which count only before the steps heading) and steps (`Bereiding`, `Bereidingswijze`, `Werkwijze`, `Instructies`, `Instructions`, `Method`, `Directions`, `Steps`, `Stappen`, `Bereiden`, `Preparation`). Markdown marks (`#`, `**`) and a closing colon are ignored. In the ingredients, a line that ends in a colon or starts with `#` is a section ("Voor de saus:"). With headings, the first line before them is the name, unless it is the yield line or, without an ingredients heading, an amount line (a yield line leaves the name to the next line, and a text that begins at the first ingredient has no name; a closing colon is dropped from the name, so a first line `Saus:` is the name; a name that holds a yield, "Lasagne voor 6 personen", sets the yield too), and the other lines before them are the description. A text with only a steps heading reads the lines before it as ingredients from the first one that starts with an amount on (`zout en peper` after `1 ui` is an ingredient), and a section line right before that first amount line (`Saus:`) is the section of the lines after it; a text with only an ingredients heading reads the first numbered line (`1. Kook`) or sentence (three words or more, no amount at its start, ending in "." or "!") after the list as a step, and every line after it too. A sentence ends the list only when no later line starts with an amount and is not a sentence itself (an amount line that ends in "." or "!" and has three words or more, "30 minuten laten rusten."), so "Zout en peper naar smaak." between ingredients stays an ingredient. A short line (at most five words) with a number right next to a word such as "personen", "porties" or "serves" sets the yield ("4 personen", "Serves 4"; a range such as "4-6 personen" or "4 tot 6 personen" gives the lower number); a longer line such as "500 g pasta (voor 4 personen)" stays an ingredient. Among the ingredients, a line is the yield only when it holds nothing but numbers, such words and a filler such as "voor" ("Voor 4 personen"), so "1 portie rijst" stays an ingredient. Step numbers ("1.", "Stap 2:", "Step 3") are removed.

Without headings the split is a guess: the first line is the name when it does not start with an amount and is not a yield line (otherwise the text has no name, and a yield line leaves the name to the next line; a closing colon is dropped, and a name that holds a yield sets it too), then a line that starts with a digit or a fraction is an ingredient and any other line is a step. A line that holds only a yield ("2 personen") sets the yield, as among the ingredients; a second yield line is left out and the first value stays. A text with no ingredient and no step gives an error and nothing opens.

### One ingredient line

`IngredientLineParser` turns a line into an amount, a unit, an ingredient and a note:

| Source line | Draft line |
|---|---|
| `1 1/2 cups plain flour` | 180 g plain flour (120 g a cup) |
| `2 cups milk` | 475 ml milk (a cup of a liquid is 235 ml, rounded) |
| `1 stick butter` | 115 g butter (113 g, rounded as the editor rounds) |
| `½ tsp salt`, `1½ el olijfolie` | 0.5 teaspoon, 1.5 tablespoon |
| `2-3 el olijfolie` | 2 tablespoons: a range takes its lower number |
| `2 eieren (groot), losgeklopt` | 2 eggs, note "groot, losgeklopt" |
| `een snufje zout` | a pinch of salt |
| `200 g`, `0 g bloem` | no ingredient or no valid amount: kept whole as the name and marked "to check" |

- Amounts: a whole number, a decimal with a point or a comma, a fraction (`1/2`, `1 1/2`, `½`), or a range with a dash or one of "to", "tot", "or", "of", "à", "á" and "a" (`2-3`, `2 to 3 cups`: the lower number is used). A second amount after a slash is skipped (`250g/9oz plain flour` is 250 g plain flour). A name that starts with more of an amount (`2 x 400 g tomaten`, `½ cup + 2 tbsp sugar`, `4oz potatoes`), with a stray mark (`/`, `.`, `)`, a dash) or with a one-letter word (`c. sugar`, `T butter`: a unit this parser does not know) is kept whole and marked "to check". A comma or a point followed by exactly three digits (`1,000 g`, `1.500 ml`) is read as neither a thousand nor a decimal: the line is kept whole and marked "to check". `0,125` is a decimal. Without an amount, "een", "a" and "an" before the exact name of a catalogue ingredient are the amount 1 (`een ui`, `an egg`); before anything else (`een beetje zout`, `a few sprigs of thyme`) they stay in the name and the line has no amount.
- Units, in Dutch and English: g, kg, ml, cl, dl, l, el/tbsp (also written e.l.), tl/tsp (t.l.), stuk(s)/piece, snufje/pinch, and the US units cup, oz, fl oz, lb and stick. cl and dl become millilitres; kg and l keep their unit.
- The ingredient is matched to the catalogue by its exact normalized name in either language, singular or plural. No match gives a new ingredient with the typed name (the editor's "+ New ingredient"). Fuzzy matching is not done: a wrong silent match is worse than a new name the author can see.
- A line the parser cannot read stays whole as the name, and is marked "to check".
- A US amount becomes metric with the NIST Handbook 44 factors (1 lb = 453.59237 g, 1 fl oz = 29.5735295625 ml, 1 cup = 8 fl oz), rounded as the editor scales amounts. A cup of a solid ingredient (flour, butter, honey) needs its weight, so it uses the catalogue's grams per cup and falls back to ml for an ingredient without one, such as a liquid. A stick of butter counts only when the line is about butter.
- A temperature in a step ("350°F", "350 °F", "350 degrees F", and "350F" for a number from 200 up) becomes °C rounded to the nearest 5, so "Bake at 350°F" reads "Bake at 175 °C". A range with one marker ("350-375°F", "350 to 375 degrees F") converts both numbers ("175-190 °C"); a range whose ends round to the same 5 is rounded to whole degrees ("75-80°F" is "24-27 °C"). Two numbers are a range when the larger is at most twice the smaller ("75-80°F", "350-375°F", "from 425 to 350°F"), and a range also reads "and", "en", "or", "of", "to" and "tot" between its numbers ("350 and 375°F"), so "Step 2 - 350°F" converts only the 350. A minus before a number after a space or a bracket is its sign ("-4°F" is "-20 °C").
- A bullet is `-`, `–`, `—`, `*`, `•`, `▪`, `●`, `·` or a checkbox (`☐`, `☑`, `☒`, `▢`, `□`) and is removed from a list line. A line that holds only a bullet or only a step number (`1.`, `Stap 3:`) is left out of the ingredients and the steps. Without headings, a line that starts with a step number and then text (`1. Meng`, `2) Bak`, `Stap 3: Serveer`) is a step; `1.5 dl melk` is still an ingredient.

### Save limits

`ImportDraftBuilder` keeps the draft inside `RecipeRules`: at most 100 ingredient lines and 50 steps, a step of at most 2,000 characters, a note of 200, a new name of 80, a section of 60. What does not fit is cut, and the summary says so. The yield is 4 when the source gives none, and "ready in" is taken only when it is between 1 and 10,080 minutes.

## Grams per cup

`Ingredient.GramsPerCup` is a nullable `int` on the catalogue. The migration `AddGramsPerCup` adds the column (additive, nullable) and fills it from `src/RSipe.DAL/Seed/20261210-grams-per-cup.csv` through `GramsPerCupSeed`: one row per ingredient with its English name, the grams, and the source. The values come from King Arthur Baking's [Ingredient Weight Chart](https://www.kingarthurbaking.com/learn/ingredient-weight-chart); a value that the chart gives per half cup, tablespoon or quarter cup is scaled to a cup. Ingredients that the chart does not hold, or holds twice with different values, are left out and keep no value. The file never changes once the migration uses it: `GramsPerCupSeedTests` pins its SHA-256, checks that it parses, that every name is in the seed list and that each row has a source, and that the migrated database holds exactly these values.

`GET /api/v1/ingredients/grams-per-cup` returns `[{"ingredientId": 7, "grams": 120}]` for the catalogue ingredients that have a value (`RecipeOrchestrator.ListGramsPerCupAsync`). It is a call of its own, so the import does not change `GET /api/v1/ingredients` or its `IngredientName` shape.

The editor shows no grams-per-cup field. The value is a catalogue fact that only the import uses.

## Logging and telemetry

- One log event per link import: `Import link {Outcome} for host {Host}`, at Information, and at Warning for `NotAllowed`. The link, its path and its query are never logged, nor is anything from the page. Two more lines at Information: a body that is not a link in JSON, and a member over the limit.
- One span `import link` from its own `ActivitySource`, `RSipe.Import`, with the tags `url.scheme` and `server.address` only. The `System.Net.Http` instrumentation is not added, because its span carries the whole address, query included. `TelemetryExtensions` adds the source.
- The text import runs in the browser and has no server event.

## Settings

None. The limits are fixed in code (`LinksPerHour`, `MaxBytes`, `MaxRedirects`, and a `TimeLimit` that only tests change). The browser's CSP stays `connect-src 'self'`: the browser only calls RSipe's own API, and the server makes the outside call.

## Files

- `src/RSipe.Lib/Import/` (`ImportedRecipe`, `ImportedLine`, `IngredientLineParser`, `ParsedLine`, `LineScan`, `UnitWords`, `UsUnits`, `UsUnit`, `TemperatureText`, `RecipeTextParser`, `RecipeJsonLd`, `ImportDraftBuilder`, `ImportDraft`, `ImportDraftLine`, `ImportReport`, `ImportPaths`, `LinkImportRequest`, `LinkImportAnswer`, `LinkImportReason`, `GramsPerCup`), `src/RSipe.Lib/RSipeJsonContext.cs`
- `src/RSipe.App/Import/` (`PublicAddress`, `AddressCheck`, `LinkImporter`, `ImportEndpoints`), `src/RSipe.App/Recipes/RecipeOrchestrator.cs`, `src/RSipe.App/Program.cs`, `src/RSipe.App/Telemetry/TelemetryExtensions.cs`
- `src/RSipe.DAL/Entities/Ingredient.cs`, `src/RSipe.DAL/Seed/20261210-grams-per-cup.csv`, `src/RSipe.DAL/Seed/GramsPerCupSeed.cs`, `src/RSipe.DAL/Seed/GramsPerCupSeedRow.cs`, `src/RSipe.DAL/Migrations/20261210081304_AddGramsPerCup.cs`
- `src/RSipe.Client/Pages/ImportPage.razor`, `src/RSipe.Client/Pages/Editor/EditBasics.razor` (the Import button and the banner), `src/RSipe.Client/Pages/Editor/` (the line mark)
- `src/RSipe.Client/Components/` (`ImportSummary.razor`, `ImportLineMark.razor`, `ImportText.cs`, `LanguageChoice.razor`), `src/RSipe.Client/Services/` (`ImportApi.cs`, `ImportDraftMapper.cs`, `RecipeEditor.cs`, `RecipeDraft.cs`, `LineDraft.cs`)
- `src/RSipe.Client/Resources/ImportStrings.resx`, `ImportStrings.nl.resx`, `ImportStrings.cs`; `src/RSipe.Client/wwwroot/css/app.css` (the "Import" block)
- `tests/RSipe.Lib.Tests/Import/`, `tests/RSipe.App.Tests/` (`LinkImporterTests`, `ImportApiTests`, `PublicAddressTests`, `GramsPerCupSeedTests`, `ImportClientTests`, `LineDraftTests`, `Support/PageServer.cs`)
