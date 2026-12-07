using Microsoft.Net.Http.Headers;

namespace RSipe.App.Hosting;

public static class LandingPageExtensions
{
    /// <summary>The Dutch landing page. The default file, index.html, is the English one.</summary>
    public const string DutchPage = "/index.nl.html";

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
                    context.Request.Path = DutchPage;
            }

            return next(context);
        });

    /// <summary>
    /// Returns true when Dutch has a higher quality than English, or the same quality and comes
    /// first. Regions count as their language (<c>nl-BE</c> is Dutch); a quality of 0 means "not
    /// wanted". Anything else, also no header at all, gets English.
    /// </summary>
    public static bool PrefersDutch(IList<StringWithQualityHeaderValue> languages)
    {
        ArgumentNullException.ThrowIfNull(languages);

        var preferred = languages
            .Select((language, order) => (Language: language, Order: order, Quality: language.Quality ?? 1))
            .Where(entry => entry.Quality > 0 && (Is(entry.Language, "nl") || Is(entry.Language, "en")))
            .OrderByDescending(entry => entry.Quality)
            .ThenBy(entry => entry.Order)
            .Select(entry => entry.Language)
            .FirstOrDefault();

        return preferred is not null && Is(preferred, "nl");
    }

    private static bool Is(StringWithQualityHeaderValue language, string code)
    {
        var value = language.Value;
        return value.Equals(code, StringComparison.OrdinalIgnoreCase)
            || (value.Length > code.Length
                && value.StartsWith(code, StringComparison.OrdinalIgnoreCase)
                && value[code.Length] == '-');
    }
}
