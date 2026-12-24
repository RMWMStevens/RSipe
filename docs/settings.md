# Settings

Every setting of the app, with its value and what it does.

| Setting | Value | What it does |
|---|---|---|
| `ConnectionStrings:RSipe` | Required. Development: `Data Source=rsipe.dev.db`. Server: set by the systemd unit | The SQLite file. Without it the app stops at start, with a message that names the setting |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Server: `http://127.0.0.1:590/api/default`, set by the systemd unit. Unset elsewhere | Turns on the export to OpenObserve. Not an `http` or `https` URL: the app stops at start, with a message that names the setting |
| `OTEL_EXPORTER_OTLP_HEADERS` | Server: in `/etc/rsipe-com/app.env` | OpenObserve's ingestion token. See [Logging](features/logging.md#settings-on-the-server) |
| `Photos:Folder` | Unset: a `photos` folder next to the SQLite file (`~/app/data/photos` on the server) | Where the recipe photos are kept; see [Photos](features/photos-server.md#storage-and-the-sweep) |
| `AllowedHosts` | Production: `rsipe.com;www.rsipe.com;127.0.0.1` | A request with another `Host` gets 400 |
| `ASPNETCORE_URLS` | Server: `http://unix:/run/rsipe-com/app.sock` | Where the app listens: a socket file, no port |
| `ASPNETCORE_ENVIRONMENT` | Server: `Production` (systemd unit). Local runs: `Development`; tests: `Testing` | Development and Testing add the Development sign-in, not in a published build |
| `Login:Enabled`, `Login:AdminEmail`, `Login:AdminName` | Off unless set. Development and Production: on. Development: `admin@example.com` | The login; see [Login](features/login.md#settings) |
| `Mail:Host`, `Mail:Port`, `Mail:User`, `Mail:Password`, `Mail:From` | Server: `/etc/rsipe-com/app.env`, never in git | SMTP for the login's mails. With the login on outside Development and Testing, the app stops at start when one is missing (not the port: 465 unless set) |
| `Mistral:ApiKey` | Server: `/etc/rsipe-com/app.env`, never in git | Turns on the translations and the AI import; see [Translations details](features/translations-details.md#the-provider) |
| `Translation:DailyCap`, `Translation:SweepMinutes`, `Translation:WakeDelaySeconds` | Unset: 200, 10, 30 | The translation sweep: provider calls per UTC day, minutes between sweeps, the wait in seconds after a save; see [Translations details](features/translations-details.md) |
| `OpenFoodFacts:BaseAddress`, `OpenFoodFacts:ImageHost`, `OpenFoodFacts:TimeoutSeconds` | Unset: `https://world.openfoodfacts.org`, `images.openfoodfacts.org`, 10 | Where the [barcode scan](features/barcode-scan.md#the-server) looks up a box and its photo, and the limit in seconds for one call |
| `Offers:Enabled`, `Offers:FetchAtStart`, `Offers:Folder` | Off unless set; Development and Production: on. FetchAtStart: false unless set, Production: on. Folder unset: `offers` next to the SQLite file; Development: `offers.dev`, ignored by git | The [offers](features/offers.md): the fetch and the routes; FetchAtStart runs one fetch at a start for what is missing; the folder holds the snapshot and the logos |
| `PrijsProfeet:BaseAddress`, `PrijsProfeet:TimeoutSeconds` | Unset: `https://www.prijsprofeet.nl`, 40 | The [offers](features/offers.md)' source, and seconds per call |

## Files

- `src/RSipe.App/appsettings.json`, `appsettings.Development.json`, `appsettings.Production.json`
- `src/RSipe.App/Offers/OffersSetup.cs`, `OffersOptions.cs`, `src/RSipe.Providers.PrijsProfeet/PrijsProfeetOptions.cs`, `src/RSipe.App/Program.cs`; the other settings' files are in [Login](features/login.md#files), [Login mail](features/mail.md#files), [Translations](features/translations.md#files), [Translations details](features/translations-details.md#files), [Photos](features/photos-server.md), [Logging](features/logging.md) and [Barcode scan](features/barcode-scan.md#files)
