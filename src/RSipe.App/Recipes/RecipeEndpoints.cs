using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using RSipe.App.Hosting;
using RSipe.App.Security;
using RSipe.App.Translations;
using RSipe.Lib;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;
using RSipe.Lib.Translation;

namespace RSipe.App.Recipes;

/// <summary>
/// The recipe API under <c>/api/v1/recipes</c> and the catalogue under <c>/api/v1/ingredients</c>.
/// Every call needs a signed-in member. The endpoints read the body, call
/// <see cref="RecipeOrchestrator"/> or <see cref="ContributionOrchestrator"/>, and turn its outcome into a status code; a refused or rejected
/// call is logged with the recipe id and the broken rules, never with who called.
/// </summary>
public static class RecipeEndpoints
{
    private const string LogCategory = "RSipe.App.Recipes";

    public static IEndpointRouteBuilder MapRecipeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var recipes = endpoints.MapGroup(RecipePaths.Recipes).AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>();
        recipes.MapGet("", ListAsync);
        recipes.MapGet("cooks", CooksAsync);
        recipes.MapGet("{id:int}", GetAsync);
        recipes.MapPost("", CreateAsync);
        recipes.MapPut("{id:int}", SaveAsync);
        recipes.MapPost("{id:int}/publish", PublishAsync);
        recipes.MapDelete("{id:int}", DeleteAsync);
        recipes.MapPost("{id:int}/views", CountViewAsync);
        recipes.MapPut("{id:int}/pin", PinAsync);
        recipes.MapDelete("{id:int}/pin", UnpinAsync);
        recipes.MapDelete("{id:int}/replaced", CloseReplacedAsync);
        recipes.MapPut("{id:int}/add", AddAsync);
        recipes.MapDelete("{id:int}/add", RemoveAddAsync);
        recipes.MapPut("{id:int}/note", SaveNoteAsync);
        recipes.MapDelete("{id:int}/note", DeleteNoteAsync);
        recipes.MapPut("{id:int}/rating", SaveRatingAsync);
        recipes.MapDelete("{id:int}/rating", DeleteRatingAsync);
        recipes.MapGet("{id:int}/cooked", CookedPeopleAsync);
        recipes.MapPut("{id:int}/cooked", SaveCookedAsync);
        recipes.MapDelete("{id:int}/cooked", UndoCookedAsync);
        recipes.MapGet("{id:int}/history", HistoryAsync);
        recipes.MapGet("{id:int}/history/{revisionId:int}", RevisionAsync);
        recipes.MapPost("{id:int}/history/{revisionId:int}/restore", RestoreAsync);
        recipes.MapGet("variations", MyVariationsAsync);
        recipes.MapPost("{id:int}/variations", AddVariationAsync);
        recipes.MapPut("{id:int}/variations/{variationId:int}", SaveVariationAsync);
        recipes.MapDelete("{id:int}/variations/{variationId:int}", RemoveVariationAsync);
        recipes.MapGet("{id:int}/translation/{language}", GetTranslationAsync);
        recipes.MapPut("{id:int}/translation/{language}", PutTranslationAsync);

        endpoints.MapGroup(RecipePaths.Ingredients).AddEndpointFilter<RequireMemberFilter>()
            .MapGet("", ListIngredientsAsync);

        return endpoints;
    }

    // The query-string values are read by RecipeQuery.TryParse, so a bad one answers 400. The search
    // text is never logged: only which parameter was wrong.
    private static async Task<IResult> ListAsync(
        HttpContext context, RecipeOrchestrator recipes, ILoggerFactory loggers, CancellationToken cancellationToken,
        string? q = null, string? by = null, string? types = null, string? ready = null, string? with = null, string? without = null, string? fits = null,
        string? readymin = null, string? eating = null, string? status = null, string? seasons = null,
        string? spice = null, string? style = null, string? rating = null, string? source = null, string? diet = null, string? allergens = null,
        string? cooked = null)
    {
        EatingPick? pick = null;
        if (!RecipeQuery.TryParse(q, by, types, ready, with, without, fits, readymin, status, seasons, spice, style, rating, source, diet, allergens, cooked, out var query, out var error)
            || !EatingPick.TryParse(eating, out pick))
        {
            error ??= "eating is not me, a group or people";
            loggers.CreateLogger(LogCategory).LogWarning("Recipe list: search rejected, {Reason}", error);
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The search is not valid: " + error + ".");
        }

        // A pick the caller may not make answers as an unknown id, and nothing of it is logged.
        return await recipes.ListAsync(Members.Id(context.User), query, pick, cancellationToken) is { } answer
            ? ListAnswer(context, answer)
            : TypedResults.NotFound();
    }

    // The corrections ride in a header, so the body stays the plain list an app from before the typo rule reads.
    private static IResult ListAnswer(HttpContext context, RecipeListAnswer answer)
    {
        if (answer.Corrections.Count > 0)
        {
            var json = JsonSerializer.Serialize(answer.Corrections.ToArray(), RSipeJsonContext.Default.SearchCorrectionArray);
            context.Response.Headers["X-RSipe-Corrected"] = Uri.EscapeDataString(json);
        }

        return TypedResults.Json(answer.Recipes, RSipeJsonContext.Default.RecipeSummaryArray);
    }

    private static async Task<JsonHttpResult<Cook[]>> CooksAsync(
        HttpContext context, RecipeOrchestrator recipes, CancellationToken cancellationToken) =>
        TypedResults.Json(await recipes.CooksAsync(Members.Id(context.User), cancellationToken), RSipeJsonContext.Default.CookArray);

    private static async Task<IResult> GetAsync(
        int id, HttpContext context, RecipeOrchestrator recipes, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        Respond(await recipes.GetAsync(id, Members.Id(context.User), Members.IsAdmin(context.User), cancellationToken), id, "read", loggers);

    private static async Task<IResult> CreateAsync(
        HttpContext context, RecipeOrchestrator recipes, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var save = await ReadBodyAsync(context.Request, cancellationToken);
        if (save is null)
            return BodyNotARecipe(loggers, null);

        var result = await recipes.CreateAsync(save, Members.Id(context.User), cancellationToken);
        return result.Outcome == RecipeOutcome.TooMany ? Limited(context, result.Wait, null, "create", loggers) : Respond(result, null, "create", loggers);
    }

    private static async Task<IResult> SaveAsync(
        int id, HttpContext context, RecipeOrchestrator recipes, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var save = await ReadBodyAsync(context.Request, cancellationToken);
        return save is null
            ? BodyNotARecipe(loggers, id)
            : Respond(await recipes.SaveAsync(id, save, Members.Id(context.User), Members.IsAdmin(context.User), cancellationToken), id, "save", loggers);
    }

    private static async Task<IResult> PublishAsync(
        int id, HttpContext context, RecipeOrchestrator recipes, ILoggerFactory loggers, CancellationToken cancellationToken) =>
        Respond(await recipes.PublishAsync(id, Members.Id(context.User), Members.IsAdmin(context.User), cancellationToken), id, "publish", loggers);

    private static async Task<IResult> DeleteAsync(
        int id, HttpContext context, RecipeOrchestrator recipes, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var outcome = await recipes.DeleteAsync(id, Members.Id(context.User), Members.IsAdmin(context.User), cancellationToken);
        return outcome == RecipeOutcome.Ok ? TypedResults.NoContent() : Respond(RecipeResult.Of(outcome), id, "delete", loggers);
    }

    private static async Task<IResult> HistoryAsync(
        int id, HttpContext context, RecipeOrchestrator recipes, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var (outcome, history) = await recipes.HistoryAsync(id, Members.Id(context.User), Members.IsAdmin(context.User), cancellationToken);
        return outcome == RecipeOutcome.Ok
            ? TypedResults.Json(history, RSipeJsonContext.Default.RecipeRevisionList)
            : Refuse(outcome, [], id, "read history", loggers);
    }

    private static async Task<IResult> RevisionAsync(
        int id, int revisionId, HttpContext context, RecipeOrchestrator recipes, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var (outcome, revision) = await recipes.RevisionAsync(id, revisionId, Members.Id(context.User), Members.IsAdmin(context.User), cancellationToken);
        return outcome == RecipeOutcome.Ok
            ? TypedResults.Json(revision, RSipeJsonContext.Default.RecipeRevisionDetails)
            : Refuse(outcome, [], id, $"read version {revisionId}", loggers);
    }

    private static async Task<IResult> RestoreAsync(
        int id, int revisionId, HttpContext context, RecipeOrchestrator recipes, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var restore = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.RecipeRestore, cancellationToken);
        if (restore is null)
        {
            loggers.CreateLogger(LogCategory).LogWarning("Recipe {RecipeId}: body rejected, it is not a restore in JSON", id);
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not a restore in JSON.");
        }

        return Respond(
            await recipes.RestoreAsync(id, revisionId, restore.Version, Members.Id(context.User), Members.IsAdmin(context.User), cancellationToken),
            id, $"restore version {revisionId}", loggers);
    }

    private static async Task<IResult> CountViewAsync(
        int id, HttpContext context, RecipeActivityOrchestrator activity, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var outcome = await activity.CountViewAsync(id, Members.Id(context.User), cancellationToken);
        return outcome == RecipeOutcome.Ok ? TypedResults.NoContent() : Refuse(outcome, [], id, "count view", loggers);
    }

    private static async Task<IResult> PinAsync(
        int id, HttpContext context, RecipeActivityOrchestrator activity, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var outcome = await activity.PinAsync(id, Members.Id(context.User), cancellationToken);
        return outcome == RecipeOutcome.Ok ? TypedResults.NoContent() : Refuse(outcome, [], id, "pin", loggers);
    }

    private static async Task<NoContent> UnpinAsync(
        int id, HttpContext context, RecipeActivityOrchestrator activity, CancellationToken cancellationToken)
    {
        await activity.UnpinAsync(id, Members.Id(context.User), cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> CloseReplacedAsync(
        int id, HttpContext context, RecipeActivityOrchestrator activity, CancellationToken cancellationToken)
    {
        await activity.CloseReplacedAsync(id, Members.Id(context.User), cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> AddAsync(
        int id, HttpContext context, RecipeActivityOrchestrator activity, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var outcome = await activity.AddAsync(id, Members.Id(context.User), cancellationToken);
        return outcome == RecipeOutcome.Ok ? TypedResults.NoContent() : Refuse(outcome, [], id, "add to my recipes", loggers);
    }

    private static async Task<NoContent> RemoveAddAsync(
        int id, HttpContext context, RecipeActivityOrchestrator activity, CancellationToken cancellationToken)
    {
        await activity.RemoveAddAsync(id, Members.Id(context.User), cancellationToken);
        return TypedResults.NoContent();
    }

    // Both answer the notes the caller reads on the recipe now. The log never gets the text, only the rules it breaks.
    private static async Task<IResult> SaveNoteAsync(
        int id, HttpContext context, PersonalNoteOrchestrator notes, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var save = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.PersonalNoteSave, cancellationToken);
        if (save is null)
        {
            loggers.CreateLogger(LogCategory).LogWarning("Recipe {RecipeId}: body rejected, it is not a note in JSON", id);
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not a note in JSON.");
        }

        var (outcome, errors, read) = await notes.SaveAsync(id, save, Members.Id(context.User), cancellationToken);
        return outcome == RecipeOutcome.Ok
            ? TypedResults.Json(read, RSipeJsonContext.Default.PersonalNoteArray)
            : Refuse(outcome, errors, id, "save note", loggers);
    }

    private static async Task<JsonHttpResult<PersonalNote[]>> DeleteNoteAsync(
        int id, HttpContext context, PersonalNoteOrchestrator notes, CancellationToken cancellationToken) =>
        TypedResults.Json(await notes.DeleteAsync(id, Members.Id(context.User), cancellationToken), RSipeJsonContext.Default.PersonalNoteArray);

    // Both answer the ratings the caller reads on the recipe now. The log never gets the stars, only the rules they break.
    private static async Task<IResult> SaveRatingAsync(
        int id, HttpContext context, RecipeRatingOrchestrator ratings, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var save = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.RecipeRatingSave, cancellationToken);
        if (save is null)
        {
            loggers.CreateLogger(LogCategory).LogWarning("Recipe {RecipeId}: body rejected, it is not a rating in JSON", id);
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not a rating in JSON.");
        }

        var (outcome, errors, read) = await ratings.SaveAsync(id, save, Members.Id(context.User), cancellationToken);
        return outcome == RecipeOutcome.Ok
            ? TypedResults.Json(read, RSipeJsonContext.Default.RecipeRatingsView)
            : Refuse(outcome, errors, id, "save rating", loggers);
    }

    // 204 when no rating is left: an answer without a body, which the client reads as Ok with no ratings.
    private static async Task<IResult> DeleteRatingAsync(
        int id, HttpContext context, RecipeRatingOrchestrator ratings, CancellationToken cancellationToken)
    {
        var read = await ratings.DeleteAsync(id, Members.Id(context.User), cancellationToken);
        return read is null ? TypedResults.NoContent() : TypedResults.Json(read, RSipeJsonContext.Default.RecipeRatingsView);
    }

    // The people the caller can mark on the recipe, for the Cooked sheet. A pick the caller may not make answers as
    // an unknown id, and nothing of it is logged.
    private static async Task<IResult> CookedPeopleAsync(
        int id, HttpContext context, CookedOrchestrator cooked, ILoggerFactory loggers, CancellationToken cancellationToken,
        string? eating = null)
    {
        if (!EatingPick.TryParse(eating, out var pick))
        {
            loggers.CreateLogger(LogCategory).LogWarning("Recipe {RecipeId}: cooked people rejected, the eating pick is not valid", id);
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The eating pick is not valid.");
        }

        return await cooked.PeopleAsync(id, Members.Id(context.User), pick, cancellationToken) is { } people
            ? TypedResults.Json(people, RSipeJsonContext.Default.CookedPersonArray)
            : TypedResults.NotFound();
    }

    // The log never gets who ate, only the recipe id and that the save was refused.
    private static async Task<IResult> SaveCookedAsync(
        int id, HttpContext context, CookedOrchestrator cooked, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var save = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.CookedSave, cancellationToken);
        if (save is null)
        {
            loggers.CreateLogger(LogCategory).LogWarning("Recipe {RecipeId}: body rejected, it is not a cooked save in JSON", id);
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not a cooked save in JSON.");
        }

        var (outcome, saved) = await cooked.SaveAsync(id, save, Members.Id(context.User), cancellationToken);
        switch (outcome)
        {
            case RecipeOutcome.Ok:
                return TypedResults.Json(saved, RSipeJsonContext.Default.CookedSaved);
            case RecipeOutcome.NotFound:
                loggers.CreateLogger(LogCategory).LogInformation("Recipe {RecipeId}: cooked save refused, no such recipe or person", id);
                return TypedResults.NotFound();
            case RecipeOutcome.Stale:
                loggers.CreateLogger(LogCategory).LogInformation("Recipe {RecipeId}: cooked save refused, the At home list changed", id);
                return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "The At home list changed. Nothing was saved.");
            default:
                loggers.CreateLogger(LogCategory).LogWarning("Recipe {RecipeId}: cooked save rejected, the day, the people or what was used are not valid", id);
                return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The day, the people or what was used are not valid.");
        }
    }

    // Undo removes the rows of an earlier save, and puts back what it took off At home (taken); the answer is 204 also
    // when the rows are gone already, and 404 when not all of it can go back: the hold ran out, the member is out of the group, or an ingredient is gone (the rows go even then).
    // A rows value that is missing or not a positive number answers 400, so a client bug does not look like a successful
    // Undo; with taken, rows may be empty: a save for a day already marked adds none.
    private static async Task<IResult> UndoCookedAsync(
        int id, HttpContext context, CookedOrchestrator cooked, ILoggerFactory loggers, CancellationToken cancellationToken,
        string? rows = null, Guid? taken = null)
    {
        IResult Rejected()
        {
            loggers.CreateLogger(LogCategory).LogWarning("Recipe {RecipeId}: cooked undo rejected, the rows are not positive numbers", id);
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The rows are not positive numbers.");
        }

        // One loop checks and collects the ids, so no number is parsed a second time after the check.
        var ids = new List<int>();
        foreach (var text in (rows ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!int.TryParse(text, out var row) || row <= 0)
                return Rejected();
            ids.Add(row);
        }
        if (ids.Count == 0 && taken is null)
            return Rejected();

        if (await cooked.UndoAsync(id, Members.Id(context.User), ids, taken, cancellationToken))
            return TypedResults.NoContent();

        loggers.CreateLogger(LogCategory).LogWarning("Recipe {RecipeId}: cooked undo could not put all of At home back", id);
        return TypedResults.NotFound();
    }

    private static async Task<JsonHttpResult<IngredientName[]>> ListIngredientsAsync(
        HttpContext context, RecipeOrchestrator recipes, CancellationToken cancellationToken) =>
        TypedResults.Json(await recipes.ListIngredientsAsync(Members.Id(context.User), cancellationToken), RSipeJsonContext.Default.IngredientNameArray);

    private static async Task<JsonHttpResult<MyVariation[]>> MyVariationsAsync(
        HttpContext context, ContributionOrchestrator contributions, CancellationToken cancellationToken) =>
        TypedResults.Json(await contributions.MineAsync(Members.Id(context.User), cancellationToken), RSipeJsonContext.Default.MyVariationArray);

    private static async Task<IResult> AddVariationAsync(
        int id, HttpContext context, ContributionOrchestrator contributions, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var save = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.ContributedVariationSave, cancellationToken);
        if (save is null)
            return BodyNotAVariation(loggers, id);

        var result = await contributions.AddAsync(id, save, Members.Id(context.User), Members.IsAdmin(context.User), cancellationToken);
        return result.Outcome == RecipeOutcome.TooMany
            ? Limited(context, result.Wait, id, "add variation", loggers)
            : RespondVariation(result, id, "add variation", loggers);
    }

    private static async Task<IResult> SaveVariationAsync(
        int id, int variationId, HttpContext context, ContributionOrchestrator contributions, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var save = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.ContributedVariationSave, cancellationToken);
        return save is null
            ? BodyNotAVariation(loggers, id)
            : RespondVariation(await contributions.SaveAsync(id, variationId, save, Members.Id(context.User), Members.IsAdmin(context.User), cancellationToken), id, $"save variation {variationId}", loggers);
    }

    private static async Task<IResult> RemoveVariationAsync(
        int id, int variationId, HttpContext context, ContributionOrchestrator contributions, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var outcome = await contributions.RemoveAsync(id, variationId, Members.Id(context.User), Members.IsAdmin(context.User), cancellationToken);
        return outcome == RecipeOutcome.Ok ? TypedResults.NoContent() : Refuse(outcome, [], id, $"remove variation {variationId}", loggers);
    }

    // The translated texts of the recipe that read in the language of the address, for the correction page.
    private static async Task<IResult> GetTranslationAsync(
        int id, string language, HttpContext context, CorrectionOrchestrator corrections, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        if (TextLanguages.Parse(language) is not { } target)
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The language is not nl or en.");
        var result = await corrections.GetAsync(id, target, Members.Id(context.User), cancellationToken);
        return result.Outcome == RecipeOutcome.Ok
            ? TypedResults.Json(result.Page, RSipeJsonContext.Default.TranslationCorrectionPage)
            : Refuse(result.Outcome, [], id, "read translation", loggers);
    }

    // A member's corrections: only the changed texts, each with the fingerprint of its original and the translation the member saw.
    private static async Task<IResult> PutTranslationAsync(
        int id, string language, HttpContext context, CorrectionOrchestrator corrections, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        if (TextLanguages.Parse(language) is not { } target)
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The language is not nl or en.");
        var save = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.TranslationCorrectionSave, cancellationToken);
        if (save is null || !save.IsComplete())
        {
            loggers.CreateLogger(LogCategory).LogWarning("Recipe {RecipeId}: body rejected, it is not a translation correction in JSON", id);
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not a translation correction in JSON.");
        }

        var result = await corrections.SaveAsync(id, target, save, Members.Id(context.User), cancellationToken);
        return result.Outcome switch
        {
            RecipeOutcome.Ok => TypedResults.Json(result.Page, RSipeJsonContext.Default.TranslationCorrectionPage),
            RecipeOutcome.TooMany => Limited(context, result.Wait, id, "correct translation", loggers),
            RecipeOutcome.Stale => StaleTranslation(loggers, id),
            _ => Refuse(result.Outcome, result.Errors ?? [], id, "correct translation", loggers),
        };
    }

    // The original or the shown translation changed since the page loaded: 409, and the page offers to load the newest version.
    private static IResult StaleTranslation(ILoggerFactory loggers, int id)
    {
        loggers.CreateLogger(LogCategory).LogInformation("Recipe {RecipeId}: correct translation refused, the translation changed since the page loaded", id);
        return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "The translation changed since this page loaded.");
    }

    private static IResult Respond(RecipeResult result, int? id, string action, ILoggerFactory loggers) => result.Outcome switch
    {
        RecipeOutcome.Ok => TypedResults.Json(result.Recipe, RSipeJsonContext.Default.RecipeDetails),
        RecipeOutcome.Created => TypedResults.Json(result.Recipe, RSipeJsonContext.Default.RecipeDetails, statusCode: StatusCodes.Status201Created),
        _ => Refuse(result.Outcome, result.Errors, id, action, loggers),
    };

    private static IResult RespondVariation(ContributionResult result, int id, string action, ILoggerFactory loggers) => result.Outcome switch
    {
        RecipeOutcome.Ok => TypedResults.Json(result.Variation, RSipeJsonContext.Default.ContributedVariation),
        RecipeOutcome.Created => TypedResults.Json(result.Variation, RSipeJsonContext.Default.ContributedVariation, statusCode: StatusCodes.Status201Created),
        _ => Refuse(result.Outcome, result.Errors, id, action, loggers),
    };

    // The answer above the daily limit: 429 with Retry-After.
    private static ProblemHttpResult Limited(HttpContext context, TimeSpan wait, int? id, string action, ILoggerFactory loggers)
    {
        loggers.CreateLogger(LogCategory).LogWarning("Recipe {RecipeId}: {Action} refused, the member is over the daily limit", id, action);
        RequestInfo.SetRetryAfter(context, wait);
        return TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests);
    }

    // The answer for an action that did not go through: a status code, with the broken rules for a 400.
    private static IResult Refuse(RecipeOutcome outcome, IReadOnlyList<RuleError> errors, int? id, string action, ILoggerFactory loggers)
    {
        var logger = loggers.CreateLogger(LogCategory);
        switch (outcome)
        {
            case RecipeOutcome.NotFound:
                logger.LogInformation("Recipe {RecipeId}: {Action} refused, no such recipe, variation or someone else's draft", id, action);
                return TypedResults.NotFound();
            case RecipeOutcome.NotAuthor:
                logger.LogWarning("Recipe {RecipeId}: {Action} refused, the caller is not the author", id, action);
                return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden);
            case RecipeOutcome.NotAllowed:
                logger.LogWarning("Recipe {RecipeId}: {Action} refused, not for this caller", id, action);
                return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden);
            case RecipeOutcome.Stale:
                logger.LogInformation("Recipe {RecipeId}: {Action} refused, based on an older version", id, action);
                return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "The recipe changed since this version.");
            default:
                logger.LogWarning("Recipe {RecipeId}: {Action} rejected, it breaks rules: {Rules}", id, action, RuleProblem.Text(errors));
                return RuleProblem.Of(errors);
        }
    }

    private static ProblemHttpResult BodyNotAVariation(ILoggerFactory loggers, int id)
    {
        loggers.CreateLogger(LogCategory).LogWarning("Recipe {RecipeId}: body rejected, it is not a variation in JSON", id);
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not a variation in JSON.");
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
