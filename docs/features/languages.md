# Languages

RSipe shows its text in Dutch or English. The app is Dutch when the browser's language is Dutch, and English otherwise; the landing page follows the browser's preference between Dutch and English. Requirements: R2 (the landing page) and R3 (the app's text from resource files).

## In the app

1. `js/app.js` picks the language, in the head before the first paint: `nl` when `navigator.language` starts with `nl`, otherwise `en`. It sets `<html lang>` to it.
2. `Program.cs` calls `AppCulture.Apply()` before anything else. It reads that language through `[JSImport]` (`rsipe.language()`), and sets the .NET culture, for the UI text and the formats, to the culture `AppCultures.For` returns.
3. All UI text comes from two resource files in `src/RSipe.Client/Resources/`: `Strings.resx` (English, also the fallback) and `Strings.nl.resx` (Dutch). Components read it with `IStringLocalizer<Strings>`, which `AddLocalization()` in `Program.cs` registers.

To add text, add the key to both `.resx` files. A key that is missing from `Strings.nl.resx` shows the English text.

### Formats without .NET culture data

The client ships without .NET's culture data (`InvariantGlobalization` in `RSipe.Client.csproj`): a cached start is faster, and the first download smaller. So `AppCultures` in `RSipe.Lib` builds the two cultures itself, with the formats the app needs:

| Culture | `1.5` | Date and time (`g`) | Long date (`D`) |
|---|---|---|---|
| `nl` | `1,5` | `7-12-2026 16:05` | `maandag 7 december 2026` |
| `en` | `1.5` | `07/12/2026 16:05` | `Monday, 7 December 2026` |

These are cases from `tests/RSipe.Lib.Tests/Globalization/AppCulturesTests.cs`.

- Both are neutral cultures (`nl`, not `nl-NL`): without culture data, .NET finds the Dutch resource file only under the name `nl`.
- Both weeks start on Monday.
- Currency and percentages keep the invariant formats (`¤1,234.50`, `50 %`) until the app shows them.
- String comparison and sorting are ordinal, by character code, in this mode ([invariant mode](https://github.com/dotnet/runtime/blob/main/docs/design/features/globalization-invariant-mode.md#string-sorting-and-searching)). So accented letters don't sort as in a dictionary.
- A third language needs its own method in `AppCultures`, next to its resource file.
- `SatelliteResourceLanguages` in `RSipe.Client.csproj` is `nl;en`, so the publish ships only the Dutch and English resources of the framework.

## On the landing page

The server picks Dutch or English from `Accept-Language`, and weighs every language in it, not only the first. See [Landing page](landing-page.md).

The two rules can differ. A browser set to German first and Dutch second gets the Dutch landing page and the English app.

## Text outside the resource files

Some text shows outside the Blazor app: before it runs, when it has failed, or when the server is down. So it can't come from the resource files.

- The caption under the start animation, in the client's `index.html`, holds "Wordt bereid…" and "Preparing…". `css/app.css` shows only the one that matches `<html lang>`.
- The error bar in the client's `index.html` shows both languages: "Er ging iets mis. / Something went wrong."
- The fallback page `deploy/rsipe-fallback.html`, which Apache serves when the app is down, shows both languages.

## Files

- `src/RSipe.Client/Resources/Strings.cs`, `src/RSipe.Client/Resources/Strings.resx`, `src/RSipe.Client/Resources/Strings.nl.resx`
- `src/RSipe.Client/Program.cs`, `src/RSipe.Client/AppCulture.cs`, `src/RSipe.Client/RSipe.Client.csproj`
- `src/RSipe.Lib/Globalization/AppCultures.cs`, `tests/RSipe.Lib.Tests/Globalization/AppCulturesTests.cs`
- `src/RSipe.Client/wwwroot/js/app.js`, `src/RSipe.Client/wwwroot/index.html`, `src/RSipe.Client/wwwroot/css/app.css`
- `src/RSipe.App/Hosting/LandingPageExtensions.cs`
- `deploy/rsipe-fallback.html`
