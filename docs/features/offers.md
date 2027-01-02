# Offers

A member sees which of their recipes have a main ingredient on offer at their supermarkets, with the euros off. The server fetches today's offers of 16 chains from PrijsProfeet twice a day, and once at a start for what is missing, matches them to the catalogue's ingredients, and keeps the matched offers in memory and in one JSON file beside the database. Requirements: Supermarket offers R1 to R22.

```mermaid
flowchart LR
    PP[PrijsProfeet] -->|today's offers, twice a day and at a start| Fetch[OffersFetchService]
    WC[Wikimedia Commons] -->|the store logos| Fetch
    Fetch -->|the matched offers| Snap[("offers.json, beside the database")]
    Snap --> API["/api/v1/offers, /api/v1/recipes/{id}/offers, /api/v1/offers/week, /api/v1/offers/list"]
    API --> Page[the offers page, a recipe's offer block, the week plan's line and the shopping list]
```

## The page

On a window of 840 x 480 px or more, the store picks and Change sit in a sidebar beside written-out recipe rows, up to 72rem wide. The rows show the offer count and euros off, and open the recipe with `?from=offers`. Below that size the page keeps its store tiles and cards ([Wide layout](wide-layout.md#home-find-and-offers)).

- The start screen's list bar on a phone shows an "Offers" ("Acties") button, and its title row on a wide screen shows "Offers" ("Aanbiedingen"), once the server has answered that the feature is on. The start screen itself shows no price, number or mark about offers (R10).
- The page "On offer this week" ("Acties deze week") opens on the store tiles while the member has no pick: 16 chains, largest first, each a toggle with logo and name. "Find" ("Zoeken") without a pick says "Pick a store first." Every tap saves the pick on the account, and leaving the account clears it (R11).
- With a pick, the top row shows the member's stores as logos on white tiles, also in the dark theme, each with the store's name for screen readers; a store without a logo shows its name (R21). "Change" opens the tiles again.
- The cards are the start screen's recipes (own, added, group), without drafts and without recipes that break the member's food rules as written or are above the [spice limit](highest-spice-level.md) (R12). Each card reads "2 on offer, €0.80 off": how many main ingredients are on offer and the euros off, most euros off first, no percentages, no store names (R13).
- The round button at the right end of the top row, on the store tiles too, opens [Statistics](statistics.md).
- A recipe opened from the page (`?from=offers`) shows an "On offer" ("Acties") block above its ingredients: per ingredient the store and product name, the price, "normally €…", the deal ("2 for €3.50", "with Lidl Plus") and the last day (R14). Opened from anywhere else, the recipe has no block. Back returns to the offers page.
- Every place with offer data links "Offers from PrijsProfeet" ("Aanbiedingen via PrijsProfeet"); the page and the recipe's block also say to check the price in the store (R15). The page has a text for no offers, for data that cannot be shown now, and the offline gate (R16).
- Prices read €2.10 in English and € 2,10 in Dutch, also in the browser without .NET culture data (R17); see [Languages](languages.md#formats-without-net-culture-data).

## The week plan's line (R19, R20)

On the week page, on the week that holds today only, a line stands above the days when a planned recipe has a main ingredient on offer in the member's stores. The server answers `GET /api/v1/offers/week?groupId=` with the first day one of the plan's chosen offers ends (E); the client adds the plan's first shopping day from today (D) and picks the text:

- D on or before E: "Best day to shop: Sat 26 Dec. The offers for this plan change after Sun 27 Dec."
- D after E: "These offers end on Sun 27 Dec, before you shop on Mon 28 Dec."
- No shopping days set: "Shop by Sun 27 Dec: the offers change after that."

The line has the credit link, no price and no product (R20). The credit link (`.offer-source` in `wwwroot/css/offers.css`) is muted text, 44 px high to tap, without an underline in any theme, as the design mockup has; it stays out of the text-link lists in `page-top-and-buttons.css`, which hold the accent links ([No text links](navigation.md#no-text-links)). Without an offer, a picked store, fresh data or an end date there is no line: all three texts name the day the offers end. The rule is `WeekOfferLine` in `src/RSipe.Lib/Offers/`; the words are `WeekLineBestDay`, `WeekLineTooLate` and `WeekLineNoDays` in `OffersStrings`.

## The shopping list's store names

A line of a main ingredient on offer at the member's stores ends in the store ("500 g chicken breast · Lidl"), with no date and no price. Opened, the line also shows the product, the price, "normally €…" and the deal. The credit link stands under "To buy" while a name shows, and "Share list" and "Copy list" keep the names, or group the text by store ([Shopping list](shopping-list.md)).

```mermaid
sequenceDiagram
    participant Page as ShoppingPage
    participant API as POST /api/v1/offers/list
    participant Snap as OfferSnapshot
    Page->>Page: sum the lines, show them
    Page->>API: per line the ingredient, the total and the shopping day
    API->>Snap: the offers of the member's stores
    API-->>Page: per ingredient the chosen offer
    Page->>Page: the names appear on the lines
```

- **Which store:** the offer that costs least for the line's total, over all the member's stores, with the same [prices and packs](#matching-and-prices-r7-r8-r9-r13) as elsewhere. "Main ingredient" counts on the total, so two recipes of 30 g make 60 g and get a name. Pieces and grams each pass it on their own. An ingredient typed new in a recipe or edit that waits on this device is not asked.
- **The shopping day:** an offer that ends before the day does not count, so another store can be named, or none. A day before today, or no day, counts as today. An offer without a last day counts for today only.
- **Where the day comes from:** "Add these days to the shopping list" keeps, per recipe, the last shopping day on or before its first cooking day, when that day is not past. A line of two recipes has the earlier day, and no day when one of them has none. "Add to shopping list" on a recipe keeps no day.
- **The list never waits:** the page asks after it shows the lines, and again when the lines change. An answer to an older question is dropped. A failed call (offline, feature off) leaves no names and no notice.

The request holds at most 2,000 lines, 6 amounts a line, no ingredient twice and no amount over 1,000,000; anything else is a 400. No log line holds a line of the list.

---

## Details

### The fetch (R1, R2, R5)

`OffersFetchService` runs twice a day, around 06:00 and 18:00 Europe/Amsterdam over `TimeProvider`, with 2.1 s between requests (under the source's 30 a minute). With `Offers:FetchAtStart` on, a start also runs one fetch, one minute after the start, for what is missing then: the chains whose offers are not fresh (younger than 24 hours) and the logos without a file. With nothing missing it sends no request and logs no line, so a restart over a fresh copy does not call the source again; an app that stops inside the minute sends nothing. The startup run is the same run as a scheduled one, with the same pace and 429 waits, and a scheduled time that passes during it still runs right after. One Information line names the number of chains and logos the startup run fetches, no product or price. A failed run retries the failed chains once after 30 minutes; a run that throws is logged, and the next scheduled run still happens. A chain counts as fetched only when all its pages came in (the answer's `total` names the page count), every row is of that chain, the rows collected match the `total`, and the answer does not say the filter was ignored; an answer that names no offers is refused too, so a source that keeps answering empty trips the outage check for every chain, also one without kept offers. Otherwise the chain keeps its older offers. A 429 whose wait is over the 30 minutes counts the chain as failed, so a long wait blocks no other chain; a shorter wait is waited out and the page asked once more. One error is logged per outage (a chain whose offers are 24 hours old or more), and the down flag lives in the snapshot file so a restart does not log the same outage again; single failed tries are warnings, without text from the source. The outage check runs at the end of a run, never at the start itself: with `FetchAtStart` a run one minute after the start decides, and an error before it would alert on old offers the run repairs.

### Matching and prices (R7, R8, R9, R13)

`OfferMatcher` matches an offer to an ingredient only when the Dutch product name says nothing beside the brand and a fixed list of neutral words (size, "biologisch", "vers"), and the store's category fits the ingredient's section; an ingredient without a section never matches. Only offers with a lower price than their normal price count; a lower loyalty price counts with its program named (R8). Only main ingredients count (R9): no staple, no section of herbs and sauces, baking, snacks, spreads, drinks or "other", no line in tablespoons, teaspoons or pinches or without an amount, and no line known to weigh under 50 g.

Per ingredient, the offer that costs least for the packs the recipe needs counts, over all the member's stores. Euros off = packs × (normal price − offer price). Packs: the recipe's lines of the ingredient added up in the pack's unit, divided by the pack and rounded up, pieces turned into grams with the catalogue's weight per piece; one pack when the units cannot be compared. A deal such as "2 for €3.50" counts at the price per piece.

### Freshness (R4)

An offer shows only while its dates include today (Amsterdam) and its chain was fetched less than 24 hours ago (`OfferFreshness`). An end date the source marks as its own estimate is left out (`PrijsProfeetSource`), so an offer can show no last day.

A chain also keeps its past offers, those that ended or left the source, for 15 days (`OfferHistory`). They never show as an offer: only the amount a Cooked save keeps reads them ([Statistics](statistics.md#the-amount-saved)). An offer that left while its dates still ran ends on the day of the last fetch that had it.

## Data

- `Users.StoreChains`: the member's chains as flags, added by the migration `AddStoreChains` with default 0, and cleared when the member leaves.
- The matched offers: in memory (`OfferSnapshot`) and in one JSON file `offers.json` in the offers folder, written to a temporary name and moved into place. The folder is the `Offers:Folder` setting, else `offers` next to the database file; Development sets it to `offers.dev`, which git ignores, so a local run puts no offer data in the repo. A restart reads the file and, with `Offers:FetchAtStart` off, fetches nothing (R3); with it on, the startup run, one minute after the start, fetches only what is missing. The offers stay out of the database and the backup: only the euros off per cooked meal are kept there ([Statistics](statistics.md#the-amount-saved)). The file's JSON has its own context (`OfferSnapshotJsonContext`), not the shared `RSipeJsonContext`: every type the shared context names rides in the client's first download, and the snapshot's types are the server's own.
- The logos: one file per chain in the same folder (`LogoFiles`), fetched once from Wikimedia Commons at most one a minute, and kept only when its SHA-256 matches the hash in the code. A download that does not match is refused and not tried again until the app restarts; a kept file that does not match counts as missing, so the next run fetches it again. After a 429 no logo is fetched until the wait Commons asked for has passed (R22).

### The API

`GET /api/v1/offers`, `GET` and `PUT /api/v1/offers/stores`, `GET /api/v1/offers/logos/{key}`, `GET /api/v1/recipes/{id}/offers`, `GET /api/v1/offers/week`, `POST /api/v1/offers/list`. Every route needs a signed-in member and answers 404 while the feature is off. No route says who the caller is, and no log line holds a product name or a price from the source.

### The switch and the source's terms

`Offers:Enabled` is false by default in code and true in `appsettings.Development.json` and `appsettings.Production.json`; while it is off, nothing is fetched and every route answers 404 (R6). `Offers:FetchAtStart` is false by default in code and true in `appsettings.Production.json`: the server fetches at a start, and the tools and the CI service test that run as Production outside the server set it to false, so they fetch nothing at their start; the 06:00 and 18:00 runs stay on. The client learns this from a 404 of the offers calls (`OffersState`). PrijsProfeet's terms ask for a credit link on every screen with the data, no price older than 24 hours, no offer data in the public repo, and deletion of the stored data within 14 days after use ends: when the feature stops for good, the offers folder is deleted by hand within 14 days. No code deletes it: turning `Offers:Enabled` off leaves `offers.json` and the logos on the server. The file keeps past offers for 15 days for [Statistics](statistics.md#the-amount-saved), and they never show: the terms (v1.21, art. 6 and 7) let a free user keep what they fetched while they use the source, and the 24-hour limit is for a price shown as current. The test data is made up. The logos are trademarks of the stores: the pick screen keeps its store field label in sight, and an (i) beside it says RSipe has no ties with them.

## Files

- `src/RSipe.Lib/Offers/` (`IOfferSource`, `OfferModels`, `OfferPaths`, `OfferPricing`, `OfferMatcher`, `MainIngredient`, `OfferFreshness`, `StoreChains`, `OffersDtos`, `OffersListRequest`, `WeekOfferLine`, `OfferHistory`), `src/RSipe.Lib/Shopping/ShoppingLineText.cs` (the text with stores), `src/RSipe.Lib/Globalization/AppCultures.cs`, `src/RSipe.Lib/RSipeJsonContext.cs`, `src/RSipe.Lib/Text/MainNavigation.cs`, `src/RSipe.Lib/Http/LimitedRead.cs`
- `src/RSipe.Providers.PrijsProfeet/` (`PrijsProfeetSource`, `CommonsLogoSource`, `PrijsProfeetOptions`, `ServiceCollectionExtensions`)
- `src/RSipe.App/Offers/` (`OffersEndpoints`, `OffersOrchestrator` and its `OffersOrchestrator.List.cs`, `OffersFetchService`, `OfferSnapshot`, `OfferSnapshotJsonContext`, `LogoFiles`, `OffersOptions`, `OffersSetup`, `OfferSavings`), `src/RSipe.App/Hosting/AmsterdamTime.cs`, `src/RSipe.App/Program.cs`, `src/RSipe.App/Login/AccountOrchestrator.cs` (leaving clears the pick), `src/RSipe.App/appsettings.Development.json`, `src/RSipe.App/appsettings.Production.json`
- `src/RSipe.DAL/Entities/User.cs` (`StoreChains`), `src/RSipe.DAL/Migrations/20261224051009_AddStoreChains.cs`
- `src/RSipe.Client/Pages/OffersPage.razor`, `src/RSipe.Client/Pages/RecipeList.razor` (the button), `src/RSipe.Client/Pages/RecipePage.razor` and its `RecipePage.State.cs`, `RecipePage.Actions.cs`, `RecipePage.Delete.cs` (the block, Back), `src/RSipe.Client/Pages/FindPage.razor`, `CookingPage.razor`, `ContributedVariationPage.razor` (the `from` value), `src/RSipe.Client/Pages/WeekPage.razor` (the offer line), `src/RSipe.Client/Pages/ShoppingPage.razor` and `ShoppingPage.Offers.cs` (the store names)
- `src/RSipe.Client/Components/RecipeCardList.razor`, `RecipeCardMarks.razor`, `RecipeTopRow.razor`, `RecipeAddMenu.razor`, `RecipeActionRow.cs`, `RecipeActionRowFactory.cs`, `RecipeActionRows.razor`, `RecipeActionColumn.razor`, `RecipeCookActions.razor`, `VariationPicker.razor`, `MakeItOffer.cs`, `RecipeText.cs`, `src/RSipe.Client/Layout/FocusAfterStart.razor`
- `src/RSipe.Client/Services/OffersApi.cs`, `OffersState.cs`, `ToggleChoice.cs`, `ShoppingDaysChoice.cs`, `GroupByStoreChoice.cs`, `src/RSipe.Client/Program.cs`
- `src/RSipe.Client/Resources/OffersStrings.resx`, `OffersStrings.nl.resx`, `src/RSipe.Client/wwwroot/css/offers.css`, `app.css`, `index.html`
- `tests/RSipe.App.Tests/OffersApiTests.cs`, `OffersFetchServiceTests.cs`, `OffersFetchAtStartTests.cs`, `LogoFilesTests.cs`, `PrijsProfeetSourceTests.cs`, `OffersPageMarkupTests.cs`, `OffersListApiTests.cs`, `ShoppingOffersMarkupTests.cs`, `WeekPageMarkupTests.cs`, `StoreChainsMigrationTests.cs` and their fakes in `Support/`, `tests/RSipe.Lib.Tests/Offers/`, `Globalization/AppCulturesTests.cs`
