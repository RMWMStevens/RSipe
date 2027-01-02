using RSipe.App.Hosting;
using RSipe.App.Security;
using RSipe.Lib;
using RSipe.Lib.Ingredients;

namespace RSipe.App.Ingredients;

/// <summary>
/// The admin's ingredient API at <c>/api/v1/admin/ingredients</c>. Every call is for the admin: a member who is not one gets 403.
/// A refused call answers 400 with the broken rules by field, and is logged with the rules' names only, never a name.
/// </summary>
public static class IngredientAdminEndpoints
{
    private const string LogCategory = "RSipe.App.Ingredients";

    public static IEndpointRouteBuilder MapIngredientAdminEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var admin = endpoints.MapGroup(IngredientAdminPaths.Ingredients)
            .AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<RequireAdminFilter>().AddEndpointFilter<JsonOnlyFilter>();
        admin.MapGet("", ListAsync);
        admin.MapGet("nevo", SearchNevoAsync);
        admin.MapPost("", AddAsync);
        admin.MapPut("{id:int}", ChangeAsync);
        admin.MapDelete("{id:int}", RemoveAsync);
        admin.MapGet("{id:int}/usage", UsageAsync);
        return endpoints;
    }

    private static async Task<IResult> ListAsync(IngredientAdminOrchestrator ingredients, CancellationToken cancellationToken) =>
        TypedResults.Json(await ingredients.ListAsync(cancellationToken), RSipeJsonContext.Default.AdminIngredientArray);

    private static async Task<IResult> SearchNevoAsync(string? q, IngredientAdminOrchestrator ingredients, CancellationToken cancellationToken) =>
        TypedResults.Json(await ingredients.SearchNevoAsync(q, cancellationToken), RSipeJsonContext.Default.NevoFoodInfoArray);

    private static async Task<IResult> UsageAsync(int id, HttpContext context, IngredientAdminOrchestrator ingredients, CancellationToken cancellationToken) =>
        await ingredients.UsageAsync(id, Members.Id(context.User), cancellationToken) is { } usage
            ? TypedResults.Json(usage, RSipeJsonContext.Default.IngredientUsage)
            : TypedResults.NotFound();

    private static async Task<IResult> AddAsync(HttpContext context, IngredientAdminOrchestrator ingredients, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var save = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.IngredientAdminSave, cancellationToken);
        return save is null
            ? NotJson(loggers)
            : Respond(await ingredients.AddAsync(save, cancellationToken), "add", null, loggers, StatusCodes.Status201Created);
    }

    private static async Task<IResult> ChangeAsync(int id, HttpContext context, IngredientAdminOrchestrator ingredients, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var save = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.IngredientAdminSave, cancellationToken);
        return save is null
            ? NotJson(loggers)
            : Respond(await ingredients.ChangeAsync(id, save, cancellationToken), "change", id, loggers, StatusCodes.Status200OK);
    }

    private static async Task<IResult> RemoveAsync(int id, IngredientAdminOrchestrator ingredients, ILoggerFactory loggers, CancellationToken cancellationToken, int[]? replaceWith = null)
    {
        var parts = replaceWith ?? [];
        var result = await ingredients.RemoveAsync(id, parts, cancellationToken);
        if (result.Outcome != IngredientAdminOutcome.Ok)
            return Respond(result, "remove", id, loggers, StatusCodes.Status200OK);

        loggers.CreateLogger(LogCategory).LogInformation("Ingredient {IngredientId}: removed, replaced by {ReplacementIds}", id, parts);
        return TypedResults.NoContent();
    }

    private static IResult Respond(IngredientAdminResult result, string action, int? id, ILoggerFactory loggers, int status)
    {
        switch (result.Outcome)
        {
            case IngredientAdminOutcome.NotFound:
                return TypedResults.NotFound();
            case IngredientAdminOutcome.Invalid:
                loggers.CreateLogger(LogCategory).LogWarning("Ingredient {IngredientId}: {Action} rejected, it breaks rules: {Rules}", id, action, RuleProblem.Text(result.Errors));
                return RuleProblem.Of(result.Errors);
            default:
                return TypedResults.Json(result.Ingredient, RSipeJsonContext.Default.AdminIngredient, statusCode: status);
        }
    }

    private static IResult NotJson(ILoggerFactory loggers)
    {
        loggers.CreateLogger(LogCategory).LogWarning("Ingredient: body rejected, it is not an ingredient in JSON");
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not an ingredient in JSON.");
    }
}
