using Microsoft.Net.Http.Headers;
using RSipe.App.Hosting;

namespace RSipe.App.Security;

/// <summary>
/// Adds the security headers and <c>X-Robots-Tag</c> to every response, including error responses,
/// and <c>Cache-Control: no-store</c> to API responses.
/// </summary>
/// <remarks>
/// The headers follow the path as the browser asked for it, read before the default-file rewrite
/// turns <c>/</c> into <c>/index.html</c>. Only <c>/</c> may be indexed.
/// </remarks>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    /// <summary>
    /// The landing page and every other path outside <c>/app</c> and <c>/api</c>. The landing page
    /// runs <c>/js/landing.js</c>, links the app's manifest and registers the app's service worker.
    /// </summary>
    public const string PageContentSecurityPolicy =
        "default-src 'none'; script-src 'self'; worker-src 'self'; manifest-src 'self'; style-src 'self'; " +
        "img-src 'self'; font-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    public const string ApiContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";

    /// <summary>The landing page's own: <see cref="PageContentSecurityPolicy"/>, and <c>/js/join.js</c> may post the form to the API.</summary>
    public const string LandingContentSecurityPolicy = PageContentSecurityPolicy + "; connect-src 'self'";

    /// <summary>
    /// Microsoft's starting policy for client-side Blazor: the runtime needs
    /// <c>'wasm-unsafe-eval'</c>. <c>connect-src 'self'</c> lets the app call <c>/api</c>. <c>img-src 'self' blob:</c>
    /// lets the editor show a picked photo before it is uploaded.
    /// </summary>
    public const string AppContentSecurityPolicy =
        "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' blob:; " +
        "connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    public const string PermissionsPolicy =
        "accelerometer=(), camera=(), geolocation=(), gyroscope=(), magnetometer=(), " +
        "microphone=(), payment=(), usb=()";

    /// <summary>The policy for <c>/app</c>: the same, and the camera for the app's own page, which scans a barcode.</summary>
    public const string AppPermissionsPolicy =
        "accelerometer=(), camera=(self), geolocation=(), gyroscope=(), magnetometer=(), " +
        "microphone=(), payment=(), usb=()";

    public const string StrictTransportSecurity = "max-age=31536000";

    public const string NoIndex = "noindex";

    public const string NoStore = "no-store";

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(static state =>
        {
            var (context, requestedPath) = ((HttpContext, PathString))state;
            AddHeaders(context, requestedPath);
            return Task.CompletedTask;
        }, (context, context.Request.Path));

        return next(context);
    }

    private static void AddHeaders(HttpContext context, PathString requestedPath)
    {
        var headers = context.Response.Headers;
        headers.ContentSecurityPolicy = ContentSecurityPolicyFor(requestedPath);
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Permissions-Policy"] = IsApp(requestedPath) ? AppPermissionsPolicy : PermissionsPolicy;
        headers["Cross-Origin-Opener-Policy"] = "same-origin";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";

        if (requestedPath.Value != "/")
        {
            headers["X-Robots-Tag"] = NoIndex;
        }

        if (context.Request.IsHttps)
        {
            headers.StrictTransportSecurity = StrictTransportSecurity;
        }

        // API answers read or set the session, and hold one member's data: no cache may keep them.
        if (ApiPaths.IsApi(requestedPath) && !headers.ContainsKey(HeaderNames.CacheControl))
        {
            headers.CacheControl = NoStore;
        }
    }

    private static string ContentSecurityPolicyFor(PathString requestedPath)
    {
        if (ApiPaths.IsApi(requestedPath))
            return ApiContentSecurityPolicy;

        if (IsApp(requestedPath))
            return AppContentSecurityPolicy;

        return requestedPath.Value is "/" or "/index.html" or "/index.nl.html" ? LandingContentSecurityPolicy : PageContentSecurityPolicy;
    }

    private static bool IsApp(PathString requestedPath) =>
        requestedPath.StartsWithSegments(ClientHostingExtensions.BasePath, StringComparison.OrdinalIgnoreCase);
}
