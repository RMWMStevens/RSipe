using RSipe.App.Hosting;
using RSipe.App.Security;
using RSipe.Lib;
using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.App.Import;

/// <summary>
/// The text import that an AI reads: pasted text (<c>POST /api/v1/import/text</c>, JSON), with or without headings. It needs a
/// signed-in member and counts once against <see cref="AiImportBudget"/>. The call makes a background job and answers 202 with its
/// id at once, as the photo import does (<see cref="ImportJobEndpoints"/>); the read runs on the queue, and the parser's recipe is
/// in the job row from the start, so a failed read still opens a draft. Over the limit the answer is 429 with
/// <c>Retry-After</c>. With no <see cref="IRecipeReader"/> registered (no <c>Mistral__ApiKey</c>) the reason is
/// <see cref="AiImportReason.NotSetUp"/> and no job is made. The text is kept in memory only and is never logged.
/// </summary>
public static class AiImportEndpoints
{
    private const string LogCategory = "RSipe.App.Import";

    public static IEndpointRouteBuilder MapAiImportEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGroup("").AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>().MapPost(ImportPaths.Text, TextAsync);
        return endpoints;
    }

    private static async Task<IResult> TextAsync(
        HttpContext context, AiImportBudget budget, ImportJobOrchestrator jobs, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var log = loggers.CreateLogger(LogCategory);
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.TextImportRequest, cancellationToken);
        var text = request?.Text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > RecipeTextParser.TextMax)
        {
            log.LogInformation("Import text: body rejected, it is not text of 1 to {Max} characters in JSON", RecipeTextParser.TextMax);
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not text in JSON.");
        }

        // The language the member picked on the Import page; absent means the automatic choice.
        var language = request?.Language;
        if (language is not null && !RecipeLanguages.IsValid(language))
        {
            log.LogInformation("Import text: rejected, the language is not nl or en");
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The language is not nl or en.");
        }

        // The reader must be set up, the member and the day must have room left, and then the job is made.
        if (context.RequestServices.GetService<IRecipeReader>() is null)
        {
            log.LogInformation("Import text: not set up, there is no Mistral__ApiKey");
            return Reason(AiImportReason.NotSetUp);
        }

        var userId = Members.Id(context.User);
        if (budget.TryTake(userId) is { } wait)
        {
            log.LogInformation("Import text: over the daily limit");
            RequestInfo.SetRetryAfter(context, wait);
            return TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests);
        }

        var id = await jobs.StartTextAsync(userId, text, language, cancellationToken);
        log.LogInformation("Import text: job {JobId} queued", id);
        return TypedResults.Json(new ImportJobStarted(id), RSipeJsonContext.Default.ImportJobStarted, statusCode: StatusCodes.Status202Accepted);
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
