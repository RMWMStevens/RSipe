using RSipe.App.Hosting;
using RSipe.App.Recipes;
using RSipe.App.Security;
using RSipe.Lib;
using RSipe.Lib.AtHome;
using RSipe.Lib.Groups;

namespace RSipe.App.AtHome;

/// <summary>
/// The At home API under <c>/api/v1/at-home</c>: the list and its items. Every call needs a signed-in member, and no
/// route says who the caller is. A group's list is open to the members who accepted the group, and a member's own
/// list to them alone; anyone else gets 404, as for a group. A refused call is logged with the ids only: never what
/// someone has at home, and never who called.
/// </summary>
public static class AtHomeEndpoints
{
    private const string LogCategory = "RSipe.App.AtHome";

    public static IEndpointRouteBuilder MapAtHomeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var list = endpoints.MapGroup(AtHomePaths.List).AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>();
        list.MapGet("", ListAsync);
        list.MapGet("recipes", RecipesAsync);
        list.MapGet("planned", PlannedAsync);
        list.MapGet("cooked", CookedAsync);
        var items = endpoints.MapGroup(AtHomePaths.Items).AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>();
        items.MapPost("", AddAsync);
        items.MapPut("{id:int}", UpdateAsync);
        items.MapDelete("{id:int}", DeleteAsync);
        items.MapPost("{id:int}/step", StepAsync);
        return endpoints;
    }

    private static async Task<IResult> ListAsync(int? groupId, HttpContext context, AtHomeOrchestrator atHome, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        await atHome.ListAsync(Members.Id(context.User), groupId, cancellationToken) is { } list
            ? TypedResults.Json(list, RSipeJsonContext.Default.AtHomeList)
            : NotFound(loggers, "read the list of group " + groupId);

    private static async Task<IResult> RecipesAsync(
        HttpContext context, RecipeOrchestrator recipes, ILoggerFactory loggers, CancellationToken cancellationToken, string? eating = null)
    {
        if (!EatingPick.TryParse(eating, out var pick))
        {
            loggers.CreateLogger(LogCategory).LogWarning("At home: recipes rejected, the eating pick is not valid");
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The eating pick is not valid.");
        }

        // A pick the caller may not make answers as an unknown id, and nothing of it is logged.
        return await recipes.AtHomeRecipesAsync(Members.Id(context.User), pick, cancellationToken) is { } found
            ? TypedResults.Json(found, RSipeJsonContext.Default.AtHomeRecipes)
            : TypedResults.NotFound();
    }

    private static async Task<IResult> PlannedAsync(HttpContext context, AtHomeOrchestrator atHome, CancellationToken cancellationToken) =>
        TypedResults.Json(await atHome.PlannedAsync(Members.Id(context.User), cancellationToken), RSipeJsonContext.Default.AtHomePlannedArray);

    // For the Cooked sheet: the caller's list, and the days on which its people already marked the recipe. A recipe the
    // caller may not see answers as an unknown id.
    private static async Task<IResult> CookedAsync(
        int recipe, HttpContext context, AtHomeOrchestrator atHome, CookedOrchestrator cooked, CancellationToken cancellationToken)
    {
        var me = Members.Id(context.User);
        if (await cooked.MarkedDaysAsync(recipe, me, cancellationToken) is not { } marked
            || await atHome.ListAsync(me, null, cancellationToken) is not { } list)
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Json(new CookedAtHome(list.Items, marked), RSipeJsonContext.Default.CookedAtHome);
    }

    private static async Task<IResult> AddAsync(int? groupId, HttpContext context, AtHomeOrchestrator atHome, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.AtHomeAddRequest, cancellationToken);
        return request is null
            ? BodyRejected(loggers, "an item")
            : Respond(await atHome.AddAsync(Members.Id(context.User), groupId, request, cancellationToken), "add", loggers);
    }

    private static async Task<IResult> StepAsync(int id, int? groupId, HttpContext context, AtHomeOrchestrator atHome, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.AtHomeStepRequest, cancellationToken);
        if (request is null)
        {
            return BodyRejected(loggers, "a step");
        }

        var result = await atHome.StepAsync(Members.Id(context.User), groupId, id, request, cancellationToken);
        // A step on the last pack takes the row off: no content, so the client takes it off too.
        return result is { Outcome: AtHomeOutcome.Ok, Item: null }
            ? TypedResults.NoContent()
            : Respond(result, "step item " + id, loggers);
    }

    private static async Task<IResult> UpdateAsync(int id, int? groupId, HttpContext context, AtHomeOrchestrator atHome, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.AtHomeUpdateRequest, cancellationToken);
        return request is null
            ? BodyRejected(loggers, "a change")
            : Respond(await atHome.UpdateAsync(Members.Id(context.User), groupId, id, request, cancellationToken), "change item " + id, loggers);
    }

    private static async Task<IResult> DeleteAsync(int id, int? groupId, HttpContext context, AtHomeOrchestrator atHome, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        await atHome.DeleteAsync(Members.Id(context.User), groupId, id, cancellationToken) == AtHomeOutcome.Ok
            ? TypedResults.NoContent()
            : NotFound(loggers, "delete item " + id);

    private static IResult Respond(AtHomeResult result, string action, ILoggerFactory loggers)
    {
        switch (result.Outcome)
        {
            case AtHomeOutcome.Ok:
                return TypedResults.Json(result.Item, RSipeJsonContext.Default.AtHomeItem);
            case AtHomeOutcome.Created:
                return TypedResults.Json(result.Item, RSipeJsonContext.Default.AtHomeItem, statusCode: StatusCodes.Status201Created);
            case AtHomeOutcome.Invalid when result.Rule is { } broken:
                // The field and the rule, never the name.
                loggers.CreateLogger(LogCategory).LogWarning("At home: {Action} rejected, it breaks rules: {Rules}", action, $"{broken.Field} {broken.Rule}");
                return RuleProblem.Of([broken]);
            case AtHomeOutcome.Full:
                loggers.CreateLogger(LogCategory).LogWarning("At home: {Action} refused, the list is full", action);
                return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "The list is full.");
            default:
                return NotFound(loggers, action);
        }
    }

    private static IResult NotFound(ILoggerFactory loggers, string action)
    {
        loggers.CreateLogger(LogCategory).LogInformation("At home: {Action} refused, no such item or list, or the caller may not see it", action);
        return TypedResults.NotFound();
    }

    private static IResult BodyRejected(ILoggerFactory loggers, string what)
    {
        loggers.CreateLogger(LogCategory).LogWarning("At home: body rejected, it is not {What} in JSON", what);
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not " + what + " in JSON.");
    }
}
