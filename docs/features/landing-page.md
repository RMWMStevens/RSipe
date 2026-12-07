# Landing page

`https://rsipe.com/` shows a short "RSipe is coming soon" page in Dutch or English, dark with light text. It is the only page that search engines may index. Requirement: R2.

## How it works

The page is two static files in `src/RSipe.App/wwwroot/`, without Blazor and without script: `index.html` (English) and `index.nl.html` (Dutch). Both use `css/landing.css`.

1. `UseLandingPageLanguage` reads `Accept-Language` on a request for `/`. When the browser prefers Dutch, it rewrites the path to `/index.nl.html`.
2. Otherwise `UseDefaultFiles` rewrites `/` to `/index.html`.
3. `MapStaticAssets` sends the file, with `Cache-Control: no-cache`.

The answer for `/` sends `Vary: Accept-Language`, so a cache keeps one copy per language. Each language has its own `ETag`.

## How the language is picked

Dutch wins when it has a higher quality (the `q=` value) than English, or the same quality and comes first. A region counts as its language: `nl-BE` is Dutch and `en-US` is English. A quality of 0 means "not wanted". Every other case gets English: a header without Dutch or English, a header that can't be read, or no header at all.

| `Accept-Language` | Page |
|---|---|
| `nl-NL` | Dutch |
| `nl-BE,en;q=0.9` | Dutch |
| `en;q=0.8, nl` | Dutch |
| `de-DE,nl;q=0.7,en;q=0.5` | Dutch |
| `en-US` | English |
| `en, nl` | English |
| `nl;q=0, en` | English |
| `de-DE` | English |
| none | English |

These are cases from `Root_ShowsTheBrowsersLanguage` in `tests/RSipe.App.Tests/LandingPageTests.cs`. The app at `/app` picks its language in another way: see [Languages](languages.md).

## Indexing

Only `/` may be indexed. Every other answer sends `X-Robots-Tag: noindex`, also `/index.html` and `/index.nl.html` when a browser asks for them by name. The security headers decide this on the path as the browser asked for it, before the rewrite. See [Security headers](security-headers.md).

## Files

- `src/RSipe.App/Hosting/LandingPageExtensions.cs`
- `src/RSipe.App/wwwroot/index.html`, `src/RSipe.App/wwwroot/index.nl.html`, `src/RSipe.App/wwwroot/css/landing.css`
- `tests/RSipe.App.Tests/LandingPageTests.cs`
