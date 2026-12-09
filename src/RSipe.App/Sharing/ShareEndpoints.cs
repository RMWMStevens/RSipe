using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using RSipe.App.Hosting;
using RSipe.App.Login;
using RSipe.App.Security;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using RSipe.Lib.Sharing;

namespace RSipe.App.Sharing;

/// <summary>
/// The share link. The member API is under <c>/api/v1/recipes/{id}/share</c>, for the share panel.
/// The public page is under <c>/r/</c> and needs no account. The code is the secret of a link, so
/// no log line holds it: logs name the recipe, and the public page logs only that a code was unknown.
/// </summary>
public static class ShareEndpoints
{
    /// <summary>The most shared pages one client key gets in an hour.</summary>
    public const int PagesPerHour = 120;

    /// <summary>The most unknown or stopped codes one client key may try in an hour.</summary>
    public const int MissesPerHour = 20;

    private const string LogCategory = "RSipe.App.Sharing";
    private const string HtmlType = "text/html; charset=utf-8";
    private static readonly TimeSpan Window = TimeSpan.FromHours(1);

    public static IEndpointRouteBuilder MapShareEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var share = endpoints.MapGroup(RecipePaths.Recipes + "/{id:int}/share")
            .AddEndpointFilter<RequireMemberFilter>()
            .AddEndpointFilter<JsonOnlyFilter>();
        share.MapGet("", GetAsync);
        share.MapPost("", MakeAsync);
        share.MapPut("", SetShowAuthorAsync);
        share.MapPost("renew", RenewAsync);
        share.MapDelete("", StopAsync);

        // HEAD too: some chat apps ask with HEAD before they fetch the page.
        endpoints.MapMethods(SharePaths.PublicRoute, [HttpMethods.Get, HttpMethods.Head], PageAsync);
        return endpoints;
    }

    private static async Task<IResult> GetAsync(
        int id, HttpContext context, ShareOrchestrator shares, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        Respond(await shares.GetAsync(id, Members.Id(context.User), cancellationToken), id, "read", context.Request, loggers);

    private static async Task<IResult> MakeAsync(
        int id, HttpContext context, ShareOrchestrator shares, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.ShareLinkRequest, cancellationToken);
        return request is null
            ? BodyRejected(loggers, id)
            : Respond(await shares.MakeAsync(id, Members.Id(context.User), request.ShowAuthor, cancellationToken), id, "make", context.Request, loggers);
    }

    private static async Task<IResult> SetShowAuthorAsync(
        int id, HttpContext context, ShareOrchestrator shares, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.ShareLinkRequest, cancellationToken);
        return request is null
            ? BodyRejected(loggers, id)
            : Respond(await shares.SetShowAuthorAsync(id, Members.Id(context.User), request.ShowAuthor, cancellationToken), id, "switch", context.Request, loggers);
    }

    private static async Task<IResult> RenewAsync(
        int id, HttpContext context, ShareOrchestrator shares, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        Respond(await shares.RenewAsync(id, Members.Id(context.User), cancellationToken), id, "renew", context.Request, loggers);

    private static async Task<IResult> StopAsync(
        int id, HttpContext context, ShareOrchestrator shares, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var outcome = await shares.StopAsync(id, Members.Id(context.User), cancellationToken);
        return outcome == ShareOutcome.Ok
            ? Logged(loggers, id, "stop", TypedResults.NoContent())
            : Respond(ShareResult.Of(outcome), id, "stop", context.Request, loggers);
    }

    private static IResult Respond(ShareResult result, int recipeId, string action, HttpRequest request, ILoggerFactory loggers)
    {
        switch (result.Outcome)
        {
            case ShareOutcome.Ok:
                return Logged(loggers, recipeId, action, TypedResults.Json(Info(result.Link!, request), RSipeJsonContext.Default.ShareLinkInfo));
            case ShareOutcome.Created:
                return Logged(loggers, recipeId, action, TypedResults.Json(Info(result.Link!, request), RSipeJsonContext.Default.ShareLinkInfo, statusCode: StatusCodes.Status201Created));
            case ShareOutcome.Draft:
                loggers.CreateLogger(LogCategory).LogInformation("Recipe {RecipeId}: share link {Action} refused, the recipe is a draft", recipeId, action);
                return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "Only a published recipe can be shared.");
            default:
                loggers.CreateLogger(LogCategory).LogInformation("Recipe {RecipeId}: share link {Action} refused, no such recipe, someone else's draft, or no link", recipeId, action);
                return TypedResults.NotFound();
        }
    }

    private static IResult Logged(ILoggerFactory loggers, int recipeId, string action, IResult result)
    {
        loggers.CreateLogger(LogCategory).LogInformation("Recipe {RecipeId}: share link {Action} done", recipeId, action);
        return result;
    }

    private static ProblemHttpResult BodyRejected(ILoggerFactory loggers, int recipeId)
    {
        loggers.CreateLogger(LogCategory).LogWarning("Recipe {RecipeId}: share body rejected, it is not a share request in JSON", recipeId);
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not a share request in JSON.");
    }

    private static ShareLinkInfo Info(ShareLink link, HttpRequest request) =>
        new($"{SiteUrl(request)}{SharePaths.Public}/{link.Code}", link.ShowAuthor);

    // The public page. Every answer says no-store, so a stopped link is gone from every cache at
    // once. A client over a limit gets 429 before any lookup.
    private static async Task<IResult> PageAsync(
        string code, HttpContext context, ShareOrchestrator shares, RequestLimits limits, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = SecurityHeadersMiddleware.NoStore;
        var text = LandingPageExtensions.PrefersDutch(context.Request) ? SharePageText.Dutch : SharePageText.English;
        var client = LoginEndpoints.ClientKey(context);
        var missKey = $"share-miss:{client}";

        var wait = limits.TryCount($"share:{client}", PagesPerHour, Window) ?? limits.WaitFor(missKey, MissesPerHour, Window);
        if (wait is not null)
            return TooMany(context, loggers, wait.Value, text);

        var recipe = ShareCode.HasShape(code) ? await shares.FindSharedAsync(code, cancellationToken) : null;
        if (recipe is not null)
            return Html(SharePageRenderer.Recipe(recipe, code, SiteUrl(context.Request), text), StatusCodes.Status200OK);

        loggers.CreateLogger(LogCategory).LogInformation("Share page: unknown or stopped code");
        return limits.TryCount(missKey, MissesPerHour, Window) is { } missWait
            ? TooMany(context, loggers, missWait, text)
            : Html(SharePageRenderer.Gone(text), StatusCodes.Status404NotFound);
    }

    private static IResult TooMany(HttpContext context, ILoggerFactory loggers, TimeSpan wait, SharePageText text)
    {
        loggers.CreateLogger(LogCategory).LogInformation("Share page: limit reached");
        context.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        return Html(SharePageRenderer.TooMany(text), StatusCodes.Status429TooManyRequests);
    }

    private static IResult Html(string html, int statusCode) => Results.Text(html, HtmlType, Encoding.UTF8, statusCode);

    // Apache keeps the Host and sends X-Forwarded-Proto, so on the server this is https://rsipe.com.
    private static string SiteUrl(HttpRequest request) => $"{request.Scheme}://{request.Host}";
}
