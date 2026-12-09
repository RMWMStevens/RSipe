using Microsoft.Net.Http.Headers;

namespace RSipe.App.Hosting;

public static class LandingPageExtensions
{
    /// <summary>The Dutch landing page. The default file, index.html, is the English one.</summary>
    private const string DutchPage = "/index.nl.html";

    /// <summary>
    /// Serves the Dutch landing page at <c>/</c> when the browser prefers Dutch to English, and
    /// tells caches that <c>/</c> depends on <c>Accept-Language</c>. Runs after the security
    /// headers, which read the path before this rewrite, so <c>/</c> stays indexable.
    /// </summary>
    public static IApplicationBuilder UseLandingPageLanguage(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            if (context.Request.Path == "/")
            {
                var response = context.Response;
                response.OnStarting(() =>
                {
                    response.Headers.Append(HeaderNames.Vary, HeaderNames.AcceptLanguage);
                    return Task.CompletedTask;
                });

                if (PrefersDutch(context.Request.GetTypedHeaders().AcceptLanguage))
                {
                    context.Request.Path = DutchPage;
                }
            }

            return next(context);
        });

    /// <summary>The same rule for the request's <c>Accept-Language</c>: the landing page and the shared recipe page use it.</summary>
    public static bool PrefersDutch(HttpRequest request) => PrefersDutch(request.GetTypedHeaders().AcceptLanguage);

    /// <summary>
    /// Returns true when Dutch has a higher quality than English, or the same quality and comes
    /// first. Regions count as their language (<c>nl-BE</c> is Dutch); a quality of 0 means "not
    /// wanted". Anything else, also no header at all, gets English. The client's <c>js/app.js</c>
    /// picks the app's language with the same rule, so change both together.
    /// </summary>
    private static bool PrefersDutch(IList<StringWithQualityHeaderValue> languages)
    {
        var preferred = languages
            .Select((language, order) => (Language: language, Order: order, Quality: language.Quality ?? 1))
            .Where(entry => entry.Quality > 0 && (Is(entry.Language, "nl") || Is(entry.Language, "en")))
            .OrderByDescending(entry => entry.Quality)
            .ThenBy(entry => entry.Order)
            .Select(entry => entry.Language)
            .FirstOrDefault();

        return preferred is not null && Is(preferred, "nl");
    }

    private static bool Is(StringWithQualityHeaderValue language, string code) =>
        language.Value.Equals(code, StringComparison.OrdinalIgnoreCase)
        || language.Value.StartsWith(code + "-", StringComparison.OrdinalIgnoreCase);
}
