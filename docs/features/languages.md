# Languages

RSipe shows its text in Dutch or English. The app follows the browser's first language; the landing page follows the browser's preference between Dutch and English. Requirements: R2 (the landing page) and R3 (the app's text from resource files).

## In the app

- All UI text comes from two resource files in `src/RSipe.Client/Resources/`: `Strings.resx` (English, also the fallback) and `Strings.nl.resx` (Dutch). Components read it with `IStringLocalizer<Strings>`, which `AddLocalization()` in `Program.cs` registers.
- The app sets no culture itself. .NET in the browser takes it from the browser's first language, `navigator.languages[0]`. This is standard behaviour, not RSipe code: the Emscripten runtime that .NET 10 uses (3.1.56) sets the locale from it ([`library_wasi.js`](https://github.com/emscripten-core/emscripten/blob/3.1.56/src/library_wasi.js#L55)).
- .NET's resource lookup falls back from the region to the language, then to the default. So `nl-NL` and `nl-BE` get `Strings.nl.resx`, and `de-DE` or any other language gets `Strings.resx`.
- `js/app.js` sets `<html lang>` to `nl` when the browser language starts with `nl`, and to `en` otherwise, to match the text. It runs in the head, before the first paint.
- `SatelliteResourceLanguages` in `RSipe.Client.csproj` is `nl;en`, so the publish ships only the Dutch and English resources of the framework.

To add text, add the key to both `.resx` files. A key that is missing from `Strings.nl.resx` shows the English text.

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
- `src/RSipe.Client/Program.cs`, `src/RSipe.Client/RSipe.Client.csproj`
- `src/RSipe.Client/wwwroot/js/app.js`, `src/RSipe.Client/wwwroot/index.html`, `src/RSipe.Client/wwwroot/css/app.css`
- `src/RSipe.App/Hosting/LandingPageExtensions.cs`
- `deploy/rsipe-fallback.html`
