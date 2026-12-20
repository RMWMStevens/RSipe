using RSipe.App.Hosting;
using RSipe.App.Security;
using RSipe.Lib;
using RSipe.Lib.Import;
using RSipe.Lib.Photos;

namespace RSipe.App.Import;

/// <summary>
/// The imports that an AI reads: one to three photos of one recipe (<c>POST /api/v1/import/photo</c>, an
/// <see cref="ImportPhotos"/> body) and pasted text that has no headings (<c>POST /api/v1/import/text</c>, JSON). Both need a
/// signed-in member and count once against <see cref="AiImportBudget"/>. The text is read during the call and answers an
/// <see cref="AiImportAnswer"/>: 200 with the recipe or 400 with the reason. The photos are read in a background job: the call
/// answers 202 with an <see cref="ImportJobStarted"/> (see <see cref="ImportJobEndpoints"/>). Over the limit the answer is 429
/// with <c>Retry-After</c>. With no <see cref="IRecipeReader"/> registered (no <c>Mistral__ApiKey</c>) the reason is
/// <see cref="AiImportReason.NotSetUp"/>. The photos and the text are kept in memory only and are never logged.
/// </summary>
public static class AiImportEndpoints
{
    private const string LogCategory = "RSipe.App.Import";

    public static IEndpointRouteBuilder MapAiImportEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGroup("").AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>().MapPost(ImportPaths.Text, TextAsync);
        return endpoints;
    }

    private static async Task<IResult> TextAsync(HttpContext context, AiImportBudget budget, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var log = loggers.CreateLogger(LogCategory);
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.TextImportRequest, cancellationToken);
        var text = request?.Text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > RecipeTextParser.TextMax)
        {
            log.LogInformation("Import text: body rejected, it is not text of 1 to {Max} characters in JSON", RecipeTextParser.TextMax);
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not text in JSON.");
        }

        return await ReadAsync(context, budget, log, reader => reader.ReadTextAsync(text, cancellationToken));
    }

    // One text import: the reader must be set up, the member and the day must have room left, and then the reader is called once.
    private static async Task<IResult> ReadAsync(HttpContext context, AiImportBudget budget, ILogger log, Func<IRecipeReader, Task<RecipeReadResult>> read)
    {
        if (context.RequestServices.GetService<IRecipeReader>() is not { } reader)
        {
            log.LogInformation("Import text: not set up, there is no Mistral__ApiKey");
            return Reason(AiImportReason.NotSetUp);
        }

        if (budget.TryTake(Members.Id(context.User)) is { } wait)
        {
            log.LogInformation("Import text: over the daily limit");
            RequestInfo.SetRetryAfter(context, wait);
            return TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests);
        }

        try
        {
            var result = await read(reader);
            if (result.Recipe.Ingredients.Count == 0 && result.Recipe.Steps.Count == 0)
            {
                log.LogInformation("Import text: no recipe found, {InputTokens} tokens in, {OutputTokens} out", result.InputTokens, result.OutputTokens);
                return Reason(AiImportReason.NoRecipe);
            }

            log.LogInformation("Import text: read, {InputTokens} tokens in, {OutputTokens} out", result.InputTokens, result.OutputTokens);
            return TypedResults.Json(new AiImportAnswer(result.Recipe, null), RSipeJsonContext.Default.AiImportAnswer);
        }
        catch (RecipeReadException exception)
        {
            // A text read keeps the answer it had before the photo jobs: a time-out is "the AI could not read this", not "took too long".
            var reason = ReasonOf(log, "text", exception);
            return Reason(reason == AiImportReason.TimedOut ? AiImportReason.Failed : reason);
        }
    }

    /// <summary>Logs a failed read and returns the reason the member sees.</summary>
    internal static AiImportReason ReasonOf(ILogger log, string kind, RecipeReadException exception)
    {
        switch (exception.Failure)
        {
            case RecipeReadFailure.Unauthorized:
                log.LogError("Import {Kind}: Mistral refused the key. Fix: set a valid key as Mistral__ApiKey in /etc/rsipe-com/app.env", kind);
                return AiImportReason.NotSetUp;
            case RecipeReadFailure.CreditUsedUp:
                log.LogWarning("Import {Kind}: the Mistral allowance is used up (402), so AI import is paused", kind);
                return AiImportReason.Paused;
            case RecipeReadFailure.RateLimited:
                log.LogWarning("Import {Kind}: Mistral answered 429, it is busy", kind);
                return AiImportReason.Busy;
            case RecipeReadFailure.TimedOut:
                log.LogWarning("Import {Kind}: the read ran past its time-out", kind);
                return AiImportReason.TimedOut;
            default:
                log.LogWarning("Import {Kind}: failed, {Failure}: {Message}", kind, exception.Failure, exception.Message);
                return AiImportReason.Failed;
        }
    }

    internal static IResult Reason(AiImportReason reason) =>
        TypedResults.Json(new AiImportAnswer(null, reason), RSipeJsonContext.Default.AiImportAnswer, statusCode: StatusCodes.Status400BadRequest);
}
