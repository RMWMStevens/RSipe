using RSipe.App.Hosting;
using RSipe.App.Security;
using RSipe.Lib;
using RSipe.Lib.Import;
using RSipe.Lib.Photos;

namespace RSipe.App.Import;

/// <summary>
/// The imports that an AI reads: one photo (<c>POST /api/v1/import/photo</c>, an <c>image/jpeg</c> body) and pasted text that
/// has no headings (<c>POST /api/v1/import/text</c>, JSON). Both need a signed-in member, count against
/// <see cref="AiImportBudget"/> and answer an <see cref="AiImportAnswer"/>: 200 with the recipe, 400 with the reason, or 429
/// with <c>Retry-After</c>. With no <see cref="IRecipeReader"/> registered (no <c>Mistral__ApiKey</c>) the reason is
/// <see cref="AiImportReason.NotSetUp"/>. The photo and the text are kept in memory for the call only and are never logged.
/// </summary>
public static class AiImportEndpoints
{
    private const string LogCategory = "RSipe.App.Import";

    public static IEndpointRouteBuilder MapAiImportEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // The photo is no JSON, so it has no JsonOnlyFilter: PhotoAsync checks the content type itself, as the dish photo does.
        endpoints.MapGroup("").AddEndpointFilter<RequireMemberFilter>().MapPost(ImportPaths.Photo, PhotoAsync);
        endpoints.MapGroup("").AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>().MapPost(ImportPaths.Text, TextAsync);
        return endpoints;
    }

    private static async Task<IResult> PhotoAsync(HttpContext context, AiImportBudget budget, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var log = loggers.CreateLogger(LogCategory);
        if (!string.Equals(context.Request.ContentType, "image/jpeg", StringComparison.OrdinalIgnoreCase))
        {
            log.LogInformation("Import photo: body rejected, it is not image/jpeg");
            return TypedResults.Problem(statusCode: StatusCodes.Status415UnsupportedMediaType);
        }

        var body = await RequestBody.ReadWithinAsync(context.Request, PhotoLimits.LargeBytes, cancellationToken);
        if (body is null)
        {
            log.LogInformation("Import photo: body rejected, it is over {MaxBytes} bytes", PhotoLimits.LargeBytes);
            return TypedResults.Problem(statusCode: StatusCodes.Status413PayloadTooLarge);
        }

        if (JpegCheck.Check(body.Value.Span, PhotoLimits.LargeEdge, PhotoLimits.LargeBytes).Broken is { } broken)
        {
            log.LogInformation("Import photo: body rejected, it breaks the JPEG rule {Rule}", broken);
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not a JPEG the app can read.");
        }

        var jpeg = body.Value;
        return await ReadAsync(context, budget, log, "photo", reader => reader.ReadPhotoAsync(jpeg, cancellationToken));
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

        return await ReadAsync(context, budget, log, "text", reader => reader.ReadTextAsync(text, cancellationToken));
    }

    // One import: the reader must be set up, the member and the day must have room left, and then the reader is called once.
    private static async Task<IResult> ReadAsync(
        HttpContext context, AiImportBudget budget, ILogger log, string kind, Func<IRecipeReader, Task<RecipeReadResult>> read)
    {
        if (context.RequestServices.GetService<IRecipeReader>() is not { } reader)
        {
            log.LogInformation("Import {Kind}: not set up, there is no Mistral__ApiKey", kind);
            return Reason(AiImportReason.NotSetUp);
        }

        if (budget.TryTake(Members.Id(context.User)) is { } wait)
        {
            log.LogInformation("Import {Kind}: over the daily limit", kind);
            RequestInfo.SetRetryAfter(context, wait);
            return TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests);
        }

        try
        {
            var result = await read(reader);
            if (result.Recipe.Ingredients.Count == 0 && result.Recipe.Steps.Count == 0)
            {
                log.LogInformation("Import {Kind}: no recipe found, {InputTokens} tokens in, {OutputTokens} out", kind, result.InputTokens, result.OutputTokens);
                return Reason(AiImportReason.NoRecipe);
            }

            log.LogInformation("Import {Kind}: read, {InputTokens} tokens in, {OutputTokens} out", kind, result.InputTokens, result.OutputTokens);
            return TypedResults.Json(new AiImportAnswer(result.Recipe, null), RSipeJsonContext.Default.AiImportAnswer);
        }
        catch (RecipeReadException exception)
        {
            return Failed(log, kind, exception);
        }
    }

    private static IResult Failed(ILogger log, string kind, RecipeReadException exception)
    {
        switch (exception.Failure)
        {
            case RecipeReadFailure.Unauthorized:
                log.LogError("Import {Kind}: Mistral refused the key. Fix: set a valid key as Mistral__ApiKey in /etc/rsipe-com/app.env", kind);
                return Reason(AiImportReason.NotSetUp);
            case RecipeReadFailure.CreditUsedUp:
                log.LogWarning("Import {Kind}: the Mistral allowance is used up (402), so AI import is paused", kind);
                return Reason(AiImportReason.Paused);
            case RecipeReadFailure.RateLimited:
                log.LogWarning("Import {Kind}: Mistral answered 429, it is busy", kind);
                return Reason(AiImportReason.Busy);
            default:
                log.LogWarning("Import {Kind}: failed, {Failure}: {Message}", kind, exception.Failure, exception.Message);
                return Reason(AiImportReason.Failed);
        }
    }

    private static IResult Reason(AiImportReason reason) =>
        TypedResults.Json(new AiImportAnswer(null, reason), RSipeJsonContext.Default.AiImportAnswer, statusCode: StatusCodes.Status400BadRequest);
}
