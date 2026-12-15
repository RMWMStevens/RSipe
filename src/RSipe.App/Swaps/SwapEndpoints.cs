using RSipe.App.Hosting;
using RSipe.App.Security;
using RSipe.Lib;
using RSipe.Lib.Swaps;

namespace RSipe.App.Swaps;

/// <summary>
/// The swaps API at <c>/api/v1/swaps</c>. Every signed-in member reads the list. Adding, changing, removing and moving
/// are for the admin: a member who is not one gets 403. A refused save is logged with the name of the broken rule only.
/// </summary>
public static class SwapEndpoints
{
    private const string LogCategory = "RSipe.App.Swaps";

    public static IEndpointRouteBuilder MapSwapEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var member = endpoints.MapGroup(SwapPaths.Swaps).AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>();
        member.MapGet("", ListAsync);

        var admin = endpoints.MapGroup(SwapPaths.Swaps).AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<RequireAdminFilter>().AddEndpointFilter<JsonOnlyFilter>();
        admin.MapPost("", AddAsync);
        admin.MapPut("{id:int}", ChangeAsync);
        admin.MapDelete("{id:int}", RemoveAsync);
        admin.MapPost("{id:int}/up", (int id, SwapOrchestrator swaps, CancellationToken cancellationToken) => MoveAsync(id, true, swaps, cancellationToken));
        admin.MapPost("{id:int}/down", (int id, SwapOrchestrator swaps, CancellationToken cancellationToken) => MoveAsync(id, false, swaps, cancellationToken));
        return endpoints;
    }

    private static async Task<IResult> ListAsync(SwapOrchestrator swaps, CancellationToken cancellationToken) =>
        TypedResults.Json(await swaps.ListAsync(cancellationToken), RSipeJsonContext.Default.CatalogueSwapArray);

    private static async Task<IResult> AddAsync(HttpContext context, SwapOrchestrator swaps, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var save = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.SwapSave, cancellationToken);
        return save is null
            ? NotJson(loggers)
            : Respond(await swaps.AddAsync(save, cancellationToken), loggers, StatusCodes.Status201Created);
    }

    private static async Task<IResult> ChangeAsync(int id, HttpContext context, SwapOrchestrator swaps, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var change = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.SwapChange, cancellationToken);
        return change is null
            ? NotJson(loggers)
            : Respond(await swaps.ChangeAsync(id, change, cancellationToken), loggers, StatusCodes.Status200OK);
    }

    private static async Task<IResult> RemoveAsync(int id, SwapOrchestrator swaps, CancellationToken cancellationToken) =>
        await swaps.RemoveAsync(id, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<IResult> MoveAsync(int id, bool up, SwapOrchestrator swaps, CancellationToken cancellationToken) =>
        await swaps.MoveAsync(id, up, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static IResult Respond(SwapResult result, ILoggerFactory loggers, int status)
    {
        if (result.NotFound)
            return TypedResults.NotFound();
        if (result.Problem is { } problem)
        {
            loggers.CreateLogger(LogCategory).LogWarning("Swap: save rejected, {Rule}", problem);
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The swap is not valid: " + problem + ".");
        }

        return TypedResults.Json(result.Swap, RSipeJsonContext.Default.CatalogueSwap, statusCode: status);
    }

    private static IResult NotJson(ILoggerFactory loggers)
    {
        loggers.CreateLogger(LogCategory).LogWarning("Swap: body rejected, it is not a swap in JSON");
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not a swap in JSON.");
    }
}
