using RSipe.App.Hosting;
using RSipe.App.Security;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;

namespace RSipe.App.Food;

/// <summary>
/// The food rules API at <c>/api/v1/me/food-rules</c>: read and replace the caller's own rules. Needs a
/// signed-in member, and no route takes a user id. A rejected save is logged with the name of the broken
/// rule only: never a value of the save, and never who called. It also serves <c>/api/v1/me/checked-food-rules</c>: the
/// caller's rules and the part of the others eating, for the Who's eating pick (<c>eating</c>).
/// </summary>
public static class FoodRulesEndpoints
{
    private const string LogCategory = "RSipe.App.Food";

    public static IEndpointRouteBuilder MapFoodRulesEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var rules = endpoints.MapGroup(FoodRulePaths.FoodRules).AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>();
        rules.MapGet("", GetAsync);
        rules.MapPut("", SaveAsync);

        endpoints.MapGroup(FoodRulePaths.CheckedFoodRules).AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>()
            .MapGet("", GetCheckedAsync);
        return endpoints;
    }

    // A pick the caller may not make and an unknown id answer alike, so neither says whether the group or person exists.
    private static async Task<IResult> GetCheckedAsync(HttpContext context, FoodRulesOrchestrator rules, CancellationToken cancellationToken, string? eating = null)
    {
        if (!EatingPick.TryParse(eating, out var pick))
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The eating value is not valid.");

        return await rules.GetCheckedAsync(Members.Id(context.User), pick, cancellationToken) is { } found
            ? TypedResults.Json(found, RSipeJsonContext.Default.CheckedFoodRules)
            : TypedResults.NotFound();
    }

    private static async Task<IResult> GetAsync(HttpContext context, FoodRulesOrchestrator rules, CancellationToken cancellationToken) =>
        TypedResults.Json(await rules.GetAsync(Members.Id(context.User), cancellationToken), RSipeJsonContext.Default.FoodRules);

    private static async Task<IResult> SaveAsync(
        HttpContext context, FoodRulesOrchestrator rules, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var save = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.FoodRulesSave, cancellationToken);
        if (save is null)
            return Rejected(loggers, "NotJson", "The body is not food rules in JSON.");

        var me = Members.Id(context.User);
        if (await rules.SaveAsync(me, save, cancellationToken) is { } problem)
            return Rejected(loggers, problem.ToString(), "The food rules are not valid: " + problem + ".");

        return TypedResults.Json(await rules.GetAsync(me, cancellationToken), RSipeJsonContext.Default.FoodRules);
    }

    private static IResult Rejected(ILoggerFactory loggers, string rule, string title)
    {
        loggers.CreateLogger(LogCategory).LogWarning("Food rules: save rejected, {Rule}", rule);
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: title);
    }
}
