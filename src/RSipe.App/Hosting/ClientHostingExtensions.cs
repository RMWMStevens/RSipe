using Microsoft.Net.Http.Headers;

namespace RSipe.App.Hosting;

public static class ClientHostingExtensions
{
    /// <summary>The path the Blazor client is served under.</summary>
    public const string BasePath = "/app";

    private const string FallbackPattern = "app/{*path:nonfile}";
    private const string IndexFile = "app/index.html";

    /// <summary>
    /// Answers every path under <c>/app</c> that is not a file with the client's index.html, so a
    /// deep link such as <c>/app/start-times</c> reloads. A missing file, such as a wrong name
    /// under <c>/app/_framework/</c>, still returns 404. <c>MapStaticAssets</c> serves the files.
    /// </summary>
    public static WebApplication MapClientFallback(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapFallbackToFile(FallbackPattern, IndexFile, new StaticFileOptions
        {
            // Same as MapStaticAssets sends for index.html: the browser checks for a new version each time.
            OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = CacheControlHeaderValue.NoCacheString,
        });

        return app;
    }
}
