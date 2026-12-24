# Licence notices and source credit

Everyone can read the notices and credits that the licences of RSipe's parts and data ask for: on About, "Licenses and sources" opens them.

## The notices file

`THIRD-PARTY-NOTICES.md` at the root of the repo holds them all: what the browser gets (.NET, ASP.NET Core and the barcode reader), the data sources, the word lists, the landing page's photos and every package of the app.

The server holds the file (an embedded resource) and gives it as plain text at `GET /third-party-notices`, outside `/app`, so the service worker leaves it alone. A change to only this file starts CI and deploys ([Deployment](deployment.md)).

```mermaid
flowchart LR
    About["About page"] -->|new tab| Route["GET /third-party-notices"]
    File["THIRD-PARTY-NOTICES.md"] -->|embedded in RSipe.App| Route
```

**Keeping it right:**

- **A new package:** `ThirdPartyNoticesTests` reads every `src/*/packages.lock.json` and fails with the names that have no row. Add the row with the licence and copyright its `.nuspec` names. A package the browser gets goes in part 1, another in part 5.
- **A new .NET version:** the three notice texts in part 1 come from .NET's packs and packages. Copy the new ones when they differ ([The .NET SDK](../dotnet-sdk.md#the-pin)).
- **A new barcode reader, data source or picture:** add its notice here too.

## Credits on the screen

- **Nutrition:** behind the (i), on the recipe page, in cooking mode and on the share page, the source line names NEVO and Portie-online with their references ([Nutrition](nutrition.md)).
- **Open Food Facts:** each screen that shows its data credits it, and a box photo's credit links to CC BY-SA ([Barcode scan](barcode-scan.md)).
- **PrijsProfeet:** every screen with offer data links "Offers from PrijsProfeet" ("Aanbiedingen via PrijsProfeet") ([Offers](offers.md)).
- **Seed data:** `src/RSipe.DAL/Seed/README.md` names each source, with its licence where it has one.

## Files

- `THIRD-PARTY-NOTICES.md`
- `src/RSipe.App/Hosting/ThirdPartyNoticesExtensions.cs`, `src/RSipe.App/RSipe.App.csproj`, `src/RSipe.Lib/Licences/ThirdPartyNoticesPaths.cs`
- `src/RSipe.Client/Pages/About.razor`, `src/RSipe.App/wwwroot/scanner/NOTICE.txt`
- `src/RSipe.DAL/Seed/README.md`
- `tests/RSipe.App.Tests/ThirdPartyNoticesTests.cs`
