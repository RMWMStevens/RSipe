using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using RSipe.App.Hosting;
using RSipe.App.Security;
using RSipe.Lib;
using RSipe.Lib.Recipes;

namespace RSipe.App.Recipes;

/// <summary>
/// The recipe API under <c>/api/v1/recipes</c> and the catalogue under <c>/api/v1/ingredients</c>.
/// Every call needs a signed-in member. The endpoints read the body, call
/// <see cref="RecipeOrchestrator"/>, and turn its outcome into a status code; a refused or rejected
/// call is logged with the recipe id and the broken rules, never with who called.
/// </summary>
public static class RecipeEndpoints
{
    private const string LogCategory = "RSipe.App.Recipes";

    /// <summary>
    /// The body limit of a recipe save, in bytes. The rules allow 50 steps and 10 variations that each
    /// read 50 steps, so 550 steps of 2000 characters; a character in JSON is at most 6 bytes (<c>\uXXXX</c>),
    /// which makes 6.6 MB. Other calls keep the server's smaller limit (<c>Program.cs</c>).
    /// </summary>
    public const long SaveBodyLimit = 8 * 1024 * 1024;

    public static IEndpointRouteBuilder MapRecipeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var saveLimit = new RequestSizeLimitAttribute(SaveBodyLimit);
        var recipes = endpoints.MapGroup(RecipePaths.Recipes).AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>();
        recipes.MapGet("", ListAsync);
        recipes.MapGet("cooks", CooksAsync);
        recipes.MapGet("{id:int}", GetAsync);
        recipes.MapPost("", CreateAsync).WithMetadata(saveLimit);
        recipes.MapPut("{id:int}", SaveAsync).WithMetadata(saveLimit);
        recipes.MapPost("{id:int}/publish", PublishAsync);
        recipes.MapDelete("{id:int}", DeleteAsync);

        endpoints.MapGroup(RecipePaths.Ingredients).AddEndpointFilter<RequireMemberFilter>()
            .MapGet("", ListIngredientsAsync);

        return endpoints;
    }

    // The query-string values are read by RecipeQuery.TryParse, so a bad one answers 400. The search
    // text is never logged: only which parameter was wrong.
    private static async Task<IResult> ListAsync(
        HttpContext context, RecipeOrchestrator recipes, ILoggerFactory loggers, CancellationToken cancellationToken,
        string? q = null, string? by = null, string? types = null, string? ready = null, string? with = null, string? without = null)
    {
        if (!RecipeQuery.TryParse(q, by, types, ready, with, without, out var query, out var error))
        {
            loggers.CreateLogger(LogCategory).LogWarning("Recipe list: search rejected, {Reason}", error);
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The search is not valid: " + error + ".");
        }

        return TypedResults.Json(await recipes.ListAsync(Members.Id(context.User), query, cancellationToken), RSipeJsonContext.Default.RecipeSummaryArray);
    }

    private static async Task<JsonHttpResult<Cook[]>> CooksAsync(
        HttpContext context, RecipeOrchestrator recipes, CancellationToken cancellationToken) =>
        TypedResults.Json(await recipes.CooksAsync(Members.Id(context.User), cancellationToken), RSipeJsonContext.Default.CookArray);

    private static async Task<IResult> GetAsync(
        int id, HttpContext context, RecipeOrchestrator recipes, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        Respond(await recipes.GetAsync(id, Members.Id(context.User), cancellationToken), id, "read", loggers);

    private static async Task<IResult> CreateAsync(
        HttpContext context, RecipeOrchestrator recipes, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var save = await ReadBodyAsync(context.Request, cancellationToken);
        return save is null
            ? BodyNotARecipe(loggers, null)
            : Respond(await recipes.CreateAsync(save, Members.Id(context.User), cancellationToken), null, "create", loggers);
    }

    private static async Task<IResult> SaveAsync(
        int id, HttpContext context, RecipeOrchestrator recipes, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var save = await ReadBodyAsync(context.Request, cancellationToken);
        return save is null
            ? BodyNotARecipe(loggers, id)
            : Respond(await recipes.SaveAsync(id, save, Members.Id(context.User), cancellationToken), id, "save", loggers);
    }

    private static async Task<IResult> PublishAsync(
        int id, HttpContext context, RecipeOrchestrator recipes, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        Respond(await recipes.PublishAsync(id, Members.Id(context.User), cancellationToken), id, "publish", loggers);

    private static async Task<IResult> DeleteAsync(
        int id, HttpContext context, RecipeOrchestrator recipes, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var outcome = await recipes.DeleteAsync(id, Members.Id(context.User), cancellationToken);
        return outcome == RecipeOutcome.Ok ? TypedResults.NoContent() : Respond(RecipeResult.Of(outcome), id, "delete", loggers);
    }

    private static async Task<JsonHttpResult<IngredientName[]>> ListIngredientsAsync(
        HttpContext context, RecipeOrchestrator recipes, CancellationToken cancellationToken) =>
        TypedResults.Json(await recipes.ListIngredientsAsync(Members.Id(context.User), cancellationToken), RSipeJsonContext.Default.IngredientNameArray);

    private static IResult Respond(RecipeResult result, int? id, string action, ILoggerFactory loggers)
    {
        var logger = loggers.CreateLogger(LogCategory);
        switch (result.Outcome)
        {
            case RecipeOutcome.Ok:
                return TypedResults.Json(result.Recipe, RSipeJsonContext.Default.RecipeDetails);
            case RecipeOutcome.Created:
                return TypedResults.Json(result.Recipe, RSipeJsonContext.Default.RecipeDetails, statusCode: StatusCodes.Status201Created);
            case RecipeOutcome.NotFound:
                logger.LogInformation("Recipe {RecipeId}: {Action} refused, no such recipe or someone else's draft", id, action);
                return TypedResults.NotFound();
            case RecipeOutcome.NotAuthor:
                logger.LogWarning("Recipe {RecipeId}: {Action} refused, the caller is not the author", id, action);
                return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden);
            case RecipeOutcome.Stale:
                logger.LogInformation("Recipe {RecipeId}: {Action} refused, based on an older version", id, action);
                return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "The recipe changed since this version.");
            default:
                var rules = string.Join(", ", result.Errors.Select(error => $"{error.Field} {error.Rule}"));
                logger.LogWarning("Recipe {RecipeId}: {Action} rejected, it breaks rules: {Rules}", id, action, rules);
                return TypedResults.ValidationProblem(result.Errors
                    .GroupBy(error => error.Field, StringComparer.Ordinal)
                    .ToDictionary(group => group.Key, group => group.Select(error => error.Rule.ToString()).Distinct().ToArray(), StringComparer.Ordinal));
        }
    }

    // Returns null for a body that is not JSON of a recipe.
    private static Task<RecipeSave?> ReadBodyAsync(HttpRequest request, CancellationToken cancellationToken) =>
        JsonBody.ReadAsync(request, RSipeJsonContext.Default.RecipeSave, cancellationToken);

    private static ProblemHttpResult BodyNotARecipe(ILoggerFactory loggers, int? id)
    {
        loggers.CreateLogger(LogCategory).LogWarning("Recipe {RecipeId}: body rejected, it is not a recipe in JSON", id);
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not a recipe in JSON.");
    }
}
