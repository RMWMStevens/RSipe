using Microsoft.Extensions.Options;
using RSipe.App.Hosting;
using RSipe.App.Security;
using RSipe.Lib;
using RSipe.Lib.Groups;
using RSipe.Lib.Offers;

namespace RSipe.App.Offers;

/// <summary>
/// The offers API under <c>/api/v1/offers</c> and a recipe's offers under <c>/api/v1/recipes/{id}/offers</c>. Every
/// call needs a signed-in member. While the feature is off (<c>Offers:Enabled</c>), every route answers 404, as
/// <c>/api/v1/me</c> does while the login is off; the filter does that for the whole group. No route says who the
/// caller is, and no log line holds a product name or a price from the source.
/// </summary>
public static class OffersEndpoints
{
    private const string LogCategory = "RSipe.App.Offers";

    public static IEndpointRouteBuilder MapOffersEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(OfferPaths.Base)
            .AddEndpointFilter<RequireMemberFilter>()
            .AddEndpointFilter<JsonOnlyFilter>()
            .AddEndpointFilter<FeatureOnFilter>();
        group.MapGet("", PageAsync);
        group.MapGet("/stores", ReadPickAsync);
        group.MapPut("/stores", SetPickAsync);
        group.MapGet("/week", WeekLineAsync);
        group.MapPost("/list", ListAsync);
        group.MapGet("/logos/{key}", Logo);
        endpoints.MapGet(OfferPaths.RecipeOffersRoute, RecipeOffersAsync)
            .AddEndpointFilter<RequireMemberFilter>()
            .AddEndpointFilter<FeatureOnFilter>();
        return endpoints;
    }

    private static async Task<IResult> PageAsync(HttpContext context, OffersOrchestrator offers, ILoggerFactory loggers, CancellationToken cancellationToken, string? eating = null)
    {
        if (!EatingPick.TryParse(eating, out var pick))
        {
            return Invalid(loggers, "eating pick");
        }

        // A pick the caller may not make answers 404, as the recipe list does, so the client fits the pick and asks again.
        return await offers.PageAsync(Members.Id(context.User), pick, cancellationToken) is { } page
            ? TypedResults.Json(page, RSipeJsonContext.Default.OffersPageResponse)
            : TypedResults.NotFound();
    }

    private static async Task<IResult> ReadPickAsync(HttpContext context, OffersOrchestrator offers, CancellationToken cancellationToken)
    {
        return TypedResults.Json(await offers.ReadPickAsync(Members.Id(context.User), cancellationToken), RSipeJsonContext.Default.StorePick);
    }

    private static async Task<IResult> SetPickAsync(HttpContext context, OffersOrchestrator offers, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.StorePick, cancellationToken);
        if (request is null)
        {
            loggers.CreateLogger(LogCategory).LogWarning("Offers: body rejected, it is not a store pick in JSON");
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not a store pick in JSON.");
        }

        return await offers.SetPickAsync(Members.Id(context.User), request.Picked, cancellationToken)
            ? TypedResults.NoContent()
            : Invalid(loggers, "store pick");
    }

    // POST, because the lines of a list do not fit an address. Nothing is stored.
    private static async Task<IResult> ListAsync(HttpContext context, OffersOrchestrator offers, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.OffersListRequest, cancellationToken);
        return request?.IsValid() == true
            ? TypedResults.Json(await offers.ListOffersAsync(Members.Id(context.User), request, cancellationToken), RSipeJsonContext.Default.RecipeOffersResponse)
            : Invalid(loggers, "shopping list");
    }

    private static IResult Logo(string key, HttpContext context, LogoFiles logos)
    {
        // Read answers null for an unknown key too, so one check covers both.
        if (logos.Read(key) is not { } logo)
        {
            return TypedResults.NotFound();
        }

        // An hour: a replaced logo has a new hash in a later release, and the address stays the same.
        context.Response.Headers.CacheControl = "private, max-age=3600";
        return TypedResults.Bytes(logo.Bytes, logo.ContentType, enableRangeProcessing: false);
    }

    private static async Task<IResult> RecipeOffersAsync(int id, HttpContext context, OffersOrchestrator offers, CancellationToken cancellationToken)
    {
        return await offers.RecipeOffersAsync(Members.Id(context.User), id, cancellationToken) is { } answer
            ? TypedResults.Json(answer, RSipeJsonContext.Default.RecipeOffersResponse)
            : TypedResults.NotFound();
    }

    private static async Task<IResult> WeekLineAsync(int? groupId, HttpContext context, OffersOrchestrator offers, CancellationToken cancellationToken)
    {
        return await offers.WeekLineAsync(Members.Id(context.User), groupId, cancellationToken) is { } answer
            ? TypedResults.Json(answer, RSipeJsonContext.Default.WeekOfferLineResponse)
            : TypedResults.NotFound();
    }

    private static IResult Invalid(ILoggerFactory loggers, string problem)
    {
        loggers.CreateLogger(LogCategory).LogWarning("Offers: call rejected, the {Problem} is not valid", problem);
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The " + problem + " is not valid.");
    }

    // While the feature is off, every route answers 404, as /api/v1/me does while the login is off.
    private sealed class FeatureOnFilter(IOptions<OffersOptions> options) : IEndpointFilter
    {
        public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
            options.Value.Enabled ? await next(context) : TypedResults.NotFound();
    }
}
