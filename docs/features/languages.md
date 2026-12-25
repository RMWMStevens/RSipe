# Languages

RSipe shows its text in Dutch or English. The landing page picks it with one rule: of the languages in the browser's settings, the first one that is Dutch or English decides, and a browser with neither gets English. So a browser set to German first and Dutch second gets Dutch. The app follows the same rule until someone picks a language on the [Settings page](settings.md#language): then that choice wins on that device. Requirements: R2 (the landing page), R3 (the app's text from resource files) and R7 (no .NET culture data).

## In the app

1. `js/app.js` picks the language, in the head before the first paint. A choice kept on this device (`rsipe.language` in `localStorage`: `nl` or `en`, from the [Settings page](settings.md#language)) wins; any other stored value counts as nothing stored. With nothing stored (the Device choice), it goes through `navigator.languages` in order, and the first entry that is Dutch or English decides: `nl`, `en`, or one of them with a region (`nl-BE`, `en-US`), in any case. A list with neither gives `en`. When the browser has no list, it uses `navigator.language`. It sets `<html lang>` to `nl` or `en`. A new choice applies at the next start, so the Settings page reloads the app after a pick.
2. `Program.cs` calls `AppCulture.Apply()` before anything else. It reads that language through `[JSImport]` (`rsipe.language()`), and sets the .NET culture, for the UI text and the formats, to the culture `AppCultures.For` returns.
3. UI text comes from resource files in `src/RSipe.Client/Resources/`: `Strings.resx` (English, also the fallback) and `Strings.nl.resx` (Dutch). Components read it with `IStringLocalizer<Strings>`, which `Program.cs` registers as the app's own `ResxLocalizer<T>` (`src/RSipe.Client/Services/ResxLocalizer.cs`): a small class that reads the `.resx` through `ResourceManager`, without the package `Microsoft.Extensions.Localization` (only its `Abstractions` package, which holds the interface). A feature may have a pair of its own, read with `IStringLocalizer<{Name}>`: `AtHomeStrings`, `ImportStrings`, `FoodStrings`, `IngredientStrings`, `NoteStrings`, `OffersStrings`, `RatingStrings`, `CookedStrings`, `StatisticsStrings` and `WeekStrings`, and `ScanStrings` in `src/RSipe.Client/Scanning/`. The same rules hold for every pair.

Some food rules texts sit in the main pair: the delete page's line, the remove label of an ingredient chip and the group page's.

To add text, add the key to both `.resx` files. `ResourceFileTests` fails when a key is in one file but not the other, or when a `.resx` file under `src/` has no Dutch or English partner. Without that test, a key missing from `Strings.nl.resx` would quietly show the English text. It also fails on a text with a word the app has another word for ([record 9 of Language](../decisions/20261207-language.md#9-which-words-does-the-app-use-when-two-mean-the-same)).

### Formats without .NET culture data

The client ships without .NET's culture data (`InvariantGlobalization` in `RSipe.Client.csproj`): a cached start is faster, and the first download smaller. So `AppCultures` in `RSipe.Lib` builds the two cultures itself, with the formats the app needs:

| Culture | The number 1.5 | Date and time (`g`) | Long date (`D`) |
|---|---|---|---|
| `nl` | `1,5` | `7-12-2026 16:05` | `maandag 7 december 2026` |
| `en` | `1.5` | `07/12/2026 16:05` | `Monday, 7 December 2026` |

These are cases from `tests/RSipe.Lib.Tests/Globalization/AppCulturesTests.cs`. That test project also runs without culture data, so these are the formats a phone shows.

- Both are neutral cultures (`nl`, not `nl-NL`): without culture data, .NET finds the Dutch resource file only under the name `nl`.
- In both, the week starts on Monday.
- Currency has the app's own formats: `AppCultures.Money` reads €2.10 in English and € 2,10 in Dutch (the currency symbol, separators and positive pattern of each culture). Percentages keep the invariant pattern (`50 %`), with the culture's decimal separator (`12,5 %` in Dutch).
- Without culture data, string comparison and sorting are ordinal, by character code ([invariant mode](https://github.com/dotnet/runtime/blob/main/docs/design/features/globalization-invariant-mode.md#string-sorting-and-searching)). So accented letters don't sort as in a dictionary.
- `Normalize` returns the string unchanged ([string normalization](https://github.com/dotnet/runtime/blob/main/docs/design/features/globalization-invariant-mode.md#string-normalization)), so .NET can't remove accents. `TextNormalizer` in `RSipe.Lib` folds them with a table of its own, so the server and the browser compare recipe and ingredient names the same way; see [Recipe data](recipe-data.md#data). For sorting as in a dictionary, use the browser's `Intl.Collator`.
- Recipe amounts use these number formats, and units and ingredient names follow the app's language, except in the lines and steps of a recipe shown in another language: see [Scaling](scaling.md#scaling).
- A recipe has a language of its own, the one its author wrote it in, which can differ from the app's: it decides the language of a new ingredient's name, see [Recipe language](recipe-data.md#recipe-language). A reader whose app language differs from the recipe's sees a machine translation, see [Translations](translations.md).
- A third language needs changes wherever `nl` is named: a method and a case in `AppCultures`, its resource file, the pick in `js/app.js`, `SatelliteResourceLanguages`, and the caption in the client's `index.html`.
- `SatelliteResourceLanguages` in `RSipe.Client.csproj` is `nl;en`, so the publish ships only the Dutch and English resources of the framework.

### Days without time zone data

The client also ships without .NET's time zone data (`InvariantTimezone`), so .NET's local time in the browser is UTC, without an error. The browser names a day on the device's clock: `rsipe.today()` and `rsipe.localDay(milliseconds)` in `js/app.js`, through `BrowserToday`, and the time of day with `rsipe.localMinutes(milliseconds)` ([Recipe history](recipe-history.md)). A moment uses its own offset, so summer and winter time are right. `ClientLocalTimeTests` reads the `.cs` and `.razor` files of `RSipe.Client` and `RSipe.Lib` and fails on a call for .NET's local time. The server keeps its time zone data: the [freezer reminder](freezer-reminders.md) needs `Europe/Amsterdam`.

## On the landing page

The server picks Dutch or English from `Accept-Language`, and can't read the device's choice from the Settings page: of the languages that are Dutch or English, the one with the highest quality (`q=`) wins, and on a tie the first. See [Landing page](landing-page.md#how-the-language-is-picked).

This is the app's rule. A browser's `Accept-Language` "generally lists the same locales as the `navigator.languages` property, with decreasing q values" ([MDN](https://developer.mozilla.org/en-US/docs/Web/API/Navigator/languages)), so the first Dutch or English entry in the list also has the highest quality in the header. The rule lives in two places, `PrefersDutch` in `LandingPageExtensions.cs` and `deviceLanguage()` in `js/app.js`: a change to one needs the same change in the other.

## Tests

- `tests/RSipe.App.Tests/ResourceFileTests.cs`: every `X.resx` under `src/` has an `X.nl.resx` with the same keys, and the other way round. Its message names each missing key and the file it is missing from. It also refuses words the app has another word for. A third language needs a change here too, and in `PrefersDutch`.
- `tests/js/app-language.test.mjs`: runs `js/app.js` in a fake browser (`tests/js/fake-app.mjs`, shared by the tests of `app.js`) for each case, with and without a stored choice, and checks `<html lang>` and `rsipe.languageChoice`. It needs only Node, with Node's own test runner and no packages. From the repo root: `node --test tests/js/*.test.mjs`. The `build` job in CI runs it.
- `Root_ShowsTheBrowsersLanguage` in `tests/RSipe.App.Tests/LandingPageTests.cs`: the landing page's cases.

Some cases of the app's pick:

| `navigator.languages` | App |
|---|---|
| `de-DE, nl` | Dutch |
| `en-US, nl` | English |
| `fr, en-GB, nl` | English |
| `nl-BE` | Dutch |
| `de-DE` | English |
| empty, with `navigator.language` `nl-NL` | Dutch |
| `en-US`, with `nl` stored | Dutch |
| `nl-NL`, with `en` stored | English |
| `nl-NL`, with `de` stored | Dutch (an unknown value counts as nothing stored) |

## Text outside the resource files

Some text shows outside the Blazor app: before it runs, when it has failed, or when the server is down. So it can't come from the resource files.

- The caption under the start animation, in the client's `index.html`, holds two pairs: "Wordt bereid…" and "Preparing…", and "Wordt bijgewerkt…" and "Updating…" (after a reload for an update, see [App updates](app-updates.md#what-the-user-sees)). `css/app.css` shows only the pair that fits the start and, in it, the one that matches `<html lang>`.
- The error bar in the client's `index.html` holds both languages ("Er ging iets mis." and "Something went wrong.", with a "Reload" button) and shows the one that matches `<html lang>`.
- The fallback page `deploy/rsipe-fallback.html`, which Apache serves when the app is down, shows both languages.
- The shared recipe page at `/r/{code}` is built on the server, in the language `PrefersDutch` picks. Its words are in `SharePageText`, not in a resource file; `ShareStyleTests` checks that the keys match in both languages and that the words equal the app's, see [Share links](share-links.md#the-shared-page-rcode).

## Files

- `src/RSipe.Client/Resources/`, `src/RSipe.Client/Scanning/ScanStrings.cs`, `ScanStrings.resx`, `ScanStrings.nl.resx`
- `src/RSipe.Client/Program.cs`, `src/RSipe.Client/AppCulture.cs`, `src/RSipe.Client/RSipe.Client.csproj`, `src/RSipe.Client/Services/ResxLocalizer.cs`
- `src/RSipe.Client/Pages/SettingsPage.razor`, `src/RSipe.Client/Services/BrowserLanguage.cs`
- `src/RSipe.Lib/Globalization/AppCultures.cs`, `tests/RSipe.Lib.Tests/Globalization/AppCulturesTests.cs`
- `src/RSipe.Client/wwwroot/js/app.js`, `src/RSipe.Client/wwwroot/index.html`, `src/RSipe.Client/wwwroot/css/app.css` (the start caption)
- `src/RSipe.App/Sharing/SharePageText.cs`
- `src/RSipe.App/Hosting/LandingPageExtensions.cs`
- `tests/RSipe.App.Tests/ResourceFileTests.cs`, `tests/RSipe.App.Tests/ResxLocalizerTests.cs`, `tests/js/app-language.test.mjs`, `tests/RSipe.App.Tests/LandingPageTests.cs`
- `src/RSipe.Client/Services/BrowserToday.cs`, `tests/RSipe.App.Tests/ClientLocalTimeTests.cs`, `tests/js/app-today.test.mjs`
- `deploy/rsipe-fallback.html`
