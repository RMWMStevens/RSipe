# Security headers

Every answer from the app carries headers that limit what a browser lets a page do, and that tell search engines to skip every path except `/`. Requirement: R11, and the noindex part of R2.

## The headers

| Header | Value | Sent |
|---|---|---|
| `Content-Security-Policy` | One of three policies, by path (below) | Always |
| `X-Content-Type-Options` | `nosniff` | Always |
| `X-Frame-Options` | `DENY` | Always |
| `Referrer-Policy` | `no-referrer` | Always |
| `Permissions-Policy` | `accelerometer=(), camera=(), geolocation=(), gyroscope=(), magnetometer=(), microphone=(), payment=(), usb=()` | Always |
| `Cross-Origin-Opener-Policy` | `same-origin` | Always |
| `Cross-Origin-Resource-Policy` | `same-origin` | Always |
| `Strict-Transport-Security` | `max-age=31536000` | Only on https |
| `X-Robots-Tag` | `noindex` | Every path except `/` |

`SecurityHeadersMiddleware` adds them just before an answer starts, so error answers get them too. It goes by the path as the browser asked for it, before the landing page rewrites `/` to a file name.

On the server the app gets plain http from Apache. It counts a request as https when Apache says so in `X-Forwarded-Proto`. The app takes that header only from a proxy on loopback, so a client can't fake it.

## The three content security policies

| Paths | Policy | Why |
|---|---|---|
| `/api` and below | `default-src 'none'; frame-ancestors 'none'` | JSON only: nothing to load |
| `/app` and below | `default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self'; connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'` | Microsoft's starting policy for Blazor WebAssembly: the .NET runtime needs `'wasm-unsafe-eval'`, and `connect-src 'self'` lets the app call `/api` |
| Every other path, such as `/` | `default-src 'none'; script-src 'self'; worker-src 'self'; manifest-src 'self'; style-src 'self'; img-src 'self'; font-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'` | Static pages. The [landing page](landing-page.md) runs `/js/landing.js`, registers the app's service worker and links the app's manifest, all from the site |

The client's `index.html` holds no inline script and no import map (`OverrideHtmlAssetPlaceholders` is `false` in `RSipe.Client.csproj`), so the app policy needs no hash that changes per build. The landing page holds no inline script or style either.

## Other protections in the app

- Under `/api`, an error becomes JSON ProblemDetails without exception details. Other paths answer with the bare status code and an empty body.
- In Production, a request whose `Host` is not in `AllowedHosts` gets 400. The hosts are in [Architecture](../architecture.md#settings).
- Kestrel sends no `Server` header and refuses request bodies over 1 MB. Apache has the same limit.
- `POST /api/v1/client-errors` needs no login, so it has limits of its own: same-origin requests only, JSON only, 16 KB, and 20 reports a minute. See [Logging](logging.md#what-the-endpoint-answers).

## The fallback page

When the app is down, Apache serves `deploy/rsipe-fallback.html` and sets its headers itself, in `deploy/rsipe-com-ssl.conf`. It sends the same set, with a stricter policy (`default-src 'none'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'`), HSTS on every answer, `noindex`, and `Cache-Control: no-store`.

## Files

- `src/RSipe.App/Security/SecurityHeadersMiddleware.cs`, `src/RSipe.App/Security/SecurityExtensions.cs`
- `src/RSipe.App/Hosting/ApiPaths.cs`, `src/RSipe.App/Hosting/ErrorHandlingExtensions.cs`
- `src/RSipe.App/Program.cs` (forwarded headers, Kestrel limits)
- `src/RSipe.App/appsettings.Production.json` (`AllowedHosts`)
- `deploy/rsipe-com-ssl.conf` (the fallback page's headers)
- `tests/RSipe.App.Tests/SecurityTests.cs`
