using System.Collections.Concurrent;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace RSipe.App.Tests.Support;

/// <summary>
/// A small web server on a free loopback port that plays a recipe site: a page with a recipe, pages
/// that refuse, redirect, hang or are too large. It keeps the paths it was asked for, so a test can
/// show that a refused fetch never reached it.
/// </summary>
public sealed class PageServer : IAsyncDisposable
{
    public const string Recipe = """
        <html><head><script type="application/ld+json">
        {"@context":"https://schema.org","@type":"Recipe","name":"Synthetic soup","recipeYield":"4 servings","totalTime":"PT30M",
         "recipeIngredient":["2 cups plain flour","1 ui"],"recipeInstructions":[{"@type":"HowToStep","text":"Bake at 350°F."}]}
        </script></head><body>text</body></html>
        """;

    private readonly WebApplication _app;
    private readonly ConcurrentQueue<string> _requests;

    private PageServer(WebApplication app, string baseAddress, ConcurrentQueue<string> requests)
    {
        _app = app;
        BaseAddress = baseAddress;
        _requests = requests;
    }

    /// <summary>For example <c>http://127.0.0.1:5001</c>, without a final slash.</summary>
    public string BaseAddress { get; }

    /// <summary>The paths asked for, in order, with the user agent of each and whether it had a cookie or a traceparent header.</summary>
    public IReadOnlyList<string> Requests => [.. _requests];

    public static async Task<PageServer> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        var app = builder.Build();
        app.Urls.Add("http://127.0.0.1:0");
        var requests = new ConcurrentQueue<string>();

        app.Use(async (context, next) =>
        {
            requests.Enqueue($"{context.Request.Path} | {context.Request.Headers.UserAgent} | cookie={context.Request.Headers.ContainsKey("Cookie")} | traceparent={context.Request.Headers.ContainsKey("traceparent")}");
            await next(context);
        });
        app.MapGet("/recipe", () => Results.Content(Recipe, "text/html; charset=utf-8"));
        app.MapGet("/latin1", () => Results.Bytes(CodePagesEncodingProvider.Instance.GetEncoding(1252)!.GetBytes(Recipe.Replace("Synthetic soup", "Mum’s crème brûlée – quick", StringComparison.Ordinal)), "text/html; charset=iso-8859-1"));
        // No charset in the header: the page names it in a meta tag only.
        app.MapGet("/meta-latin1", () => Results.Bytes(CodePagesEncodingProvider.Instance.GetEncoding(1252)!.GetBytes(Recipe.Replace("<head>", "<head><meta charset=\"windows-1252\">", StringComparison.Ordinal).Replace("Synthetic soup", "Crème brûlée", StringComparison.Ordinal)), "text/html"));
        app.MapGet("/meta-http-equiv", () => Results.Bytes(CodePagesEncodingProvider.Instance.GetEncoding(1252)!.GetBytes(Recipe.Replace("<head>", "<head><meta http-equiv=\"Content-Type\" content=\"text/html; charset=ISO-8859-1\">", StringComparison.Ordinal).Replace("Synthetic soup", "Crème brûlée", StringComparison.Ordinal)), "text/html"));
        // A UTF-16 label in a meta tag reads as UTF-8 (the tag itself is ASCII); the header's charset wins over the tag.
        app.MapGet("/meta-utf16", () => Results.Bytes(Encoding.UTF8.GetBytes(Recipe.Replace("<head>", "<head><meta charset=\"utf-16\">", StringComparison.Ordinal).Replace("Synthetic soup", "Crème brûlée", StringComparison.Ordinal)), "text/html"));
        app.MapGet("/header-wins", () => Results.Bytes(Encoding.UTF8.GetBytes(Recipe.Replace("<head>", "<head><meta charset=\"windows-1252\">", StringComparison.Ordinal).Replace("Synthetic soup", "Crème brûlée", StringComparison.Ordinal)), "text/html; charset=utf-8"));
        app.MapGet("/utf7", () => Results.Bytes(Encoding.ASCII.GetBytes(Recipe), "text/html; charset=utf-7"));
        app.MapGet("/badgzip", async (HttpContext context) =>
        {
            context.Response.Headers.ContentEncoding = "gzip";
            await context.Response.Body.WriteAsync("this is not gzip"u8.ToArray());
        });
        app.MapGet("/chunked", async (HttpContext context) =>
        {
            // More than the size limit and no Content-Length, so only the limit while reading stops it.
            context.Response.ContentType = "text/html";
            var chunk = new byte[64 * 1024];
            Array.Fill(chunk, (byte)'a');
            for (var index = 0; index < 40; index++)
            {
                await context.Response.Body.WriteAsync(chunk);
            }
        });
        app.MapGet("/broken-escape", () => Results.Content(Recipe.Replace("Synthetic soup", "\\ud800", StringComparison.Ordinal), "text/html; charset=utf-8"));
        app.MapGet("/plain", () => Results.Content("<html><body>no recipe</body></html>", "text/html"));
        app.MapGet("/forbidden", () => Results.StatusCode(StatusCodes.Status403Forbidden));
        app.MapGet("/error", () => Results.StatusCode(StatusCodes.Status500InternalServerError));
        app.MapGet("/redirect", () => Results.Redirect("/recipe"));
        app.MapGet("/redirect-private", () => Results.Redirect("http://10.0.0.1/secret"));
        app.MapGet("/redirect-port", () => Results.Redirect("http://127.0.0.1:22/x"));
        app.MapGet("/redirect-ftp", () => Results.Redirect("ftp://example.com/x"));
        app.MapGet("/loop", () => Results.Redirect("/loop"));
        app.MapGet("/big", () => Results.Content(new string('a', 2 * 1024 * 1024 + 10), "text/html"));
        app.MapGet("/hang", async (CancellationToken cancellationToken) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), cancellationToken);
            return Results.Ok();
        });
        app.MapGet("/cookie", (HttpContext context) =>
        {
            context.Response.Cookies.Append("session", "abc");
            return Results.Redirect("/recipe");
        });

        await app.StartAsync();
        return new PageServer(app, app.Urls.Single(), requests);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();
}
