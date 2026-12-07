using RSipe.App.Hosting;

namespace RSipe.App.Security;

/// <summary>
/// Adds the security headers and <c>X-Robots-Tag</c> to every response, including error responses.
/// </summary>
/// <remarks>
/// The headers follow the path as the browser asked for it, read before the default-file rewrite
/// turns <c>/</c> into <c>/index.html</c>. Only <c>/</c> may be indexed.
/// </remarks>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public const string PageContentSecurityPolicy =
        "default-src 'none'; style-src 'self'; img-src 'self'; font-src 'self'; " +
        "base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    public const string ApiContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";

    public const string PermissionsPolicy =
        "accelerometer=(), camera=(), geolocation=(), gyroscope=(), magnetometer=(), " +
        "microphone=(), payment=(), usb=()";

    public const string StrictTransportSecurity = "max-age=31536000";

    public const string NoIndex = "noindex";

    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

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
        headers.ContentSecurityPolicy = ApiPaths.IsApi(requestedPath)
            ? ApiContentSecurityPolicy
            : PageContentSecurityPolicy;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Permissions-Policy"] = PermissionsPolicy;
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
    }
}
