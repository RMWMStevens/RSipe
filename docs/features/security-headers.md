# Security headers

Every answer from the app carries headers that limit what a browser lets a page do, and that tell search engines to skip every path except `/`. Requirement: R11, and the noindex part of R2.

## The headers

| Header | Value | Sent |
|---|---|---|
| `Content-Security-Policy` | One of three policies, by path (below) | Always |
| `X-Content-Type-Options` | `nosniff` | Always |
| `X-Frame-Options` | `DENY` | Always |
| `Referrer-Policy` | `no-referrer` | Always |
| `Permissions-Policy` | `accelerometer=(), camera=(), geolocation=(), gyroscope=(), magnetometer=(), microphone=(), payment=(), usb=()`; under `/app` the same with `camera=(self)` (the barcode scan) | Always |
| `Cross-Origin-Opener-Policy` | `same-origin` | Always |
| `Cross-Origin-Resource-Policy` | `same-origin` | Always |
| `Strict-Transport-Security` | `max-age=31536000` | Only on https |
| `Cache-Control` | `no-store` | Under `/api`, unless the answer sets its own: API answers read or set the session and hold one member's data. A member's photo sets its own, see [Photos](photos-server.md#on-the-server) |
| `X-Robots-Tag` | `noindex` | Every path except `/` |
| `Clear-Site-Data` | `"cache"` | On the answers to sign-out, "Sign out on all devices" and leaving (`LoginEndpoints`): the browser drops its cache of the site, with the viewed photos. The offline start stays: the service worker's files and the app's own storage are not the HTTP cache |

The camera is allowed only for the app's own pages, to scan a barcode ([Barcode scan](barcode-scan.md)): the landing page, the share pages and the API keep `camera=()`, and no other feature is allowed. The scan makes no request to another site: the server asks Open Food Facts, and the reader's files come from `/scanner/` on the same site, so `connect-src` and `script-src` stay `'self'`.

`SecurityHeadersMiddleware` adds them just before an answer starts, so error answers get them too. It goes by the path as the browser asked for it, before the landing page rewrites `/` to a file name.

On the server the app gets plain http from Apache. It counts a request as https when Apache says so in `X-Forwarded-Proto`. The app takes that header only through its socket file, which only Apache and its own user can use, or from loopback, so a client can't fake it.

## The three content security policies

| Paths | Policy | Why |
|---|---|---|
| `/api` and below | `default-src 'none'; frame-ancestors 'none'` | JSON only: nothing to load |
| `/app` and below | `default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' blob:; connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'` | Microsoft's starting policy for Blazor WebAssembly: the .NET runtime needs `'wasm-unsafe-eval'`, and `connect-src 'self'` lets the app call `/api`. `img-src` has `blob:` for the photo previews of the [editor](photos.md#in-the-browser) and the Import page; no other policy allows it |
| Every other path, such as `/` and `/r/{code}` | `default-src 'none'; script-src 'self'; worker-src 'self'; manifest-src 'self'; style-src 'self'; img-src 'self'; font-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'`, and on `/`, `/index.html` and `/index.nl.html` also `connect-src 'self'` | Static pages. The [landing page](landing-page.md) runs its scripts, registers the app's service worker, links the app's manifest and sends the [join request form](join-requests.md), all from or to the site. The [shared recipe page](share-links.md) uses only `style-src` and `img-src`: it has no script and no inline style |

The client's `index.html` holds no inline script and no import map (`OverrideHtmlAssetPlaceholders` is `false` in `RSipe.Client.csproj`), so the app policy needs no hash that changes per build. The landing page holds no inline script or style either.

## Other protections in the app

- Under `/api`, an error becomes JSON ProblemDetails without exception details. Other paths answer with the bare status code and an empty body (a crash too, so its 500 keeps the headers), except `/r/{code}`, whose 404 and 429 answers are short HTML pages.
- In Production, a request whose `Host` is not in `AllowedHosts` gets 400. The hosts are in [Architecture](../architecture.md#settings).
- Kestrel sends no `Server` header and refuses request bodies over 1 MiB (1,048,576 bytes), with 413 problem details under `/api` ([the size budget](recipe-api.md#the-size-budget)). Apache has the same limit for a body that announces its size, and answers its own plain-text 413; a body without a size is limited by the app only.
- `GET` or `HEAD /r/{code}`, the [shared recipe page](share-links.md#limits), needs no login either: it has limits per client of 120 pages and 20 unknown codes an hour, and every answer is `no-store`.
- `POST /api/v1/client-errors` needs no login, so it has limits of its own: same-origin requests only, JSON only, 16 KB, and 5 reports a minute per client address, 20 in all. See [Client error reports](client-errors.md#what-the-endpoint-answers).

## Calls from other sites

A page on another site can make the browser send a form post to RSipe, with RSipe's cookies. Three things stop such a call from acting as a member:

- The session cookie `__Host-rsipe-session` is `SameSite=Strict`: the browser sends it only with calls that RSipe's own pages start. The Development sign-in's cookie is `Strict` too.
- `JsonOnlyFilter` answers 415 to a call that changes data with a body that is not JSON. A form can only post form or text bodies; a JSON body from another site needs the browser to ask RSipe first (a CORS preflight). Two calls take photos instead and check the type themselves, with 415 for any other: the photo upload (`application/vnd.rsipe.photo`, [Photos](photos-server.md#on-the-server)) and the photo import (`application/vnd.rsipe.import-photos`, [Photo import](photo-import.md)). A form can't send these types either.
- The app allows no CORS: it sends no `Access-Control-Allow-Origin`, so the browser never lets another site read an answer or send JSON.

So the app needs no antiforgery token. The limits on asking for codes and on sign-in tries are in [Login](login.md#limits).

## The fallback page

When the app is down, Apache serves `deploy/rsipe-fallback.html` and sets its headers itself, in `deploy/rsipe-com-ssl.conf`. It sends the same set, with a stricter policy (`default-src 'none'; style-src 'sha256-…'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'`), HSTS on every answer, `noindex`, and `Cache-Control: no-store`. So nothing loads and no script runs: the one thing allowed is the page's own `<style>` block, by the hash of its text ([Connection](connection.md#on-the-server)).

## Files

- `src/RSipe.App/Security/SecurityHeadersMiddleware.cs`, `src/RSipe.App/Security/SecurityExtensions.cs`
- `src/RSipe.App/Hosting/ApiPaths.cs`, `src/RSipe.App/Hosting/ErrorHandlingExtensions.cs`
- `src/RSipe.App/Security/JsonOnlyFilter.cs`, `src/RSipe.App/Login/Sessions.cs` (the session cookie), `src/RSipe.App/Login/LoginEndpoints.cs` (`Clear-Site-Data`)
- `src/RSipe.App/Photos/PhotoEndpoints.cs` (the photo upload's content type), `src/RSipe.App/Import/ImportJobEndpoints.cs` (the photo import's)
- `src/RSipe.App/Program.cs` (forwarded headers, Kestrel limits)
- `src/RSipe.App/appsettings.Production.json` (`AllowedHosts`)
- `deploy/rsipe-com-ssl.conf` (the fallback page's headers)
- `tests/RSipe.App.Tests/SecurityTests.cs`, `tests/RSipe.App.Tests/SessionTests.cs`
