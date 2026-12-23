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
/// <c>/api/v1/me</c> does while the login is off. No route says who the caller is, and no log line holds a product
/// name or a price from the source.
/// </summary>
public static class OffersEndpoints
{
    private const string LogCategory = "RSipe.App.Offers";

    public static IEndpointRouteBuilder MapOffersEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(OfferPaths.Base).AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>();
        group.MapGet("", PageAsync);
        group.MapGet("/stores", ReadPickAsync);
        group.MapPut("/stores", SetPickAsync);
        group.MapGet("/logos/{key}", LogoAsync);
        endpoints.MapGet(OfferPaths.RecipeOffersRoute, RecipeOffersAsync).AddEndpointFilter<RequireMemberFilter>();
        return endpoints;
    }

    private static async Task<IResult> PageAsync(HttpContext context, OffersOrchestrator offers, IOptions<OffersOptions> options, ILoggerFactory loggers, CancellationToken cancellationToken, string? eating = null)
    {
        if (!options.Value.Enabled)
        {
            return TypedResults.NotFound();
        }

        if (!EatingPick.TryParse(eating, out var pick))
        {
            return Invalid(loggers, "eating pick");
        }

        return TypedResults.Json(await offers.PageAsync(Members.Id(context.User), pick, cancellationToken), RSipeJsonContext.Default.OffersPageResponse);
    }

    private static async Task<IResult> ReadPickAsync(HttpContext context, OffersOrchestrator offers, IOptions<OffersOptions> options, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled)
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Json(await offers.ReadPickAsync(Members.Id(context.User), cancellationToken), RSipeJsonContext.Default.StorePickResponse);
    }

    private static async Task<IResult> SetPickAsync(HttpContext context, OffersOrchestrator offers, IOptions<OffersOptions> options, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled)
        {
            return TypedResults.NotFound();
        }

        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.StorePickResponse, cancellationToken);
        if (request is null)
        {
            loggers.CreateLogger(LogCategory).LogWarning("Offers: body rejected, it is not a store pick in JSON");
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not a store pick in JSON.");
        }

        return await offers.SetPickAsync(Members.Id(context.User), request.Picked, cancellationToken)
            ? TypedResults.NoContent()
            : Invalid(loggers, "store pick");
    }

    private static IResult LogoAsync(string key, HttpContext context, LogoFiles logos, IOptions<OffersOptions> options)
    {
        if (!options.Value.Enabled || StoreChainList.OfKey(key) is null)
        {
            return TypedResults.NotFound();
        }

        if (logos.Read(key) is not { } logo)
        {
            return TypedResults.NotFound();
        }

        // An hour: a replaced logo has a new hash in a later release, and the address stays the same.
        context.Response.Headers.CacheControl = "private, max-age=3600";
        return TypedResults.Bytes(logo.Bytes, logo.ContentType, enableRangeProcessing: false);
    }

    private static async Task<IResult> RecipeOffersAsync(int id, HttpContext context, OffersOrchestrator offers, IOptions<OffersOptions> options, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled)
        {
            return TypedResults.NotFound();
        }

        return await offers.RecipeOffersAsync(Members.Id(context.User), id, cancellationToken) is { } answer
            ? TypedResults.Json(answer, RSipeJsonContext.Default.RecipeOffersResponse)
            : TypedResults.NotFound();
    }

    private static IResult Invalid(ILoggerFactory loggers, string problem)
    {
        loggers.CreateLogger(LogCategory).LogWarning("Offers: call rejected, the {Problem} is not valid", problem);
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The " + problem + " is not valid.");
    }
}
