using RSipe.App.Hosting;
using RSipe.App.Security;
using RSipe.Lib;
using RSipe.Lib.Import;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;

namespace RSipe.App.Import;

/// <summary>
/// The photo import and the jobs API. <c>POST /api/v1/import/photo</c> takes one to three photos of one recipe (an
/// <see cref="ImportPhotos"/> body) and the picked language as the <c>X-RSipe-Language</c> header (absent for the automatic
/// choice), counts one import against the <see cref="AiImportBudget"/>, queues the read and answers
/// 202 with the id of the job. The text import starts its job in <see cref="AiImportEndpoints"/>. The jobs of the signed-in
/// member, of photos and of text: <c>GET /api/v1/import/jobs</c> lists them, <c>GET /api/v1/import/jobs/{id}</c> reads a done
/// one and <c>DELETE</c> removes a done or failed one. A job of another member is a 404. The photos and the text are kept in
/// memory for the read only, and never logged. See docs/features/photo-import.md.
/// </summary>
public static class ImportJobEndpoints
{
    private const string LogCategory = "RSipe.App.Import";

    public static IEndpointRouteBuilder MapImportJobEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // The photos are no JSON, so the photo call has no JsonOnlyFilter: PhotoAsync checks the content type itself, as the dish photo does.
        var members = endpoints.MapGroup("").AddEndpointFilter<RequireMemberFilter>();
        members.MapPost(ImportPaths.Photo, PhotoAsync);
        members.MapGet(ImportPaths.Jobs, ListAsync);
        members.MapGet(string.Format(ImportPaths.Job, "{id:int}"), ReadAsync);
        members.MapDelete(string.Format(ImportPaths.Job, "{id:int}"), RemoveAsync);
        return endpoints;
    }

    private static async Task<IResult> PhotoAsync(
        HttpContext context, AiImportBudget budget, ImportJobOrchestrator jobs, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var log = loggers.CreateLogger(LogCategory);
        if (!string.Equals(context.Request.ContentType, ImportPhotos.BundleType, StringComparison.OrdinalIgnoreCase))
        {
            log.LogInformation("Import photo: body rejected, it is not {Type}", ImportPhotos.BundleType);
            return TypedResults.Problem(statusCode: StatusCodes.Status415UnsupportedMediaType);
        }

        // The language the member picked on the Import page; absent means the automatic choice.
        var header = context.Request.Headers["X-RSipe-Language"].FirstOrDefault();
        string? language = null;
        if (!string.IsNullOrEmpty(header))
        {
            if (!RecipeLanguages.IsValid(header))
            {
                log.LogInformation("Import photo: rejected, the language header is not nl or en");
                return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The language header is not nl or en.");
            }

            language = header;
        }

        var body = await RequestBody.ReadWithinAsync(context.Request, ImportPhotos.MaxBodyBytes, cancellationToken);
        if (body is null)
        {
            log.LogInformation("Import photo: body rejected, it is over {MaxBytes} bytes", ImportPhotos.MaxBodyBytes);
            return TypedResults.Problem(statusCode: StatusCodes.Status413PayloadTooLarge);
        }

        if (ImportPhotos.TryRead(body.Value, out var photos) is { } broken)
        {
            log.LogInformation("Import photo: body rejected, it breaks the photo rule {Rule}", broken);
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not one to three JPEGs the app can read.");
        }

        if (context.RequestServices.GetService<IRecipeReader>() is null)
        {
            log.LogInformation("Import photo: not set up, there is no Mistral__ApiKey");
            return AiImportEndpoints.Reason(AiImportReason.NotSetUp);
        }

        var userId = Members.Id(context.User);
        if (budget.TryTake(userId) is { } wait)
        {
            log.LogInformation("Import photo: over the daily limit");
            RequestInfo.SetRetryAfter(context, wait);
            return TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests);
        }

        var id = await jobs.StartAsync(userId, photos, language, cancellationToken);
        log.LogInformation("Import photo: job {JobId} queued, {Count} photos", id, photos.Count);
        return TypedResults.Json(new ImportJobStarted(id), RSipeJsonContext.Default.ImportJobStarted, statusCode: StatusCodes.Status202Accepted);
    }

    private static async Task<IResult> ListAsync(HttpContext context, ImportJobOrchestrator jobs, CancellationToken cancellationToken) =>
        TypedResults.Json(await jobs.ListAsync(Members.Id(context.User), cancellationToken), RSipeJsonContext.Default.ImportJobSummaryArray);

    // A done job answers 200 with the recipe (and the reason when the parser read it), a failed one 400 with the reason (as the
    // other imports do), one that still reads 409.
    private static async Task<IResult> ReadAsync(int id, HttpContext context, ImportJobOrchestrator jobs, CancellationToken cancellationToken)
    {
        var read = await jobs.ReadAsync(Members.Id(context.User), id, cancellationToken);
        if (!read.Found)
            return TypedResults.NotFound();

        return read.Answer is null
            ? TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "The job still reads.")
            : TypedResults.Json(
                read.Answer,
                RSipeJsonContext.Default.AiImportAnswer,
                statusCode: read.Answer.Recipe is not null ? StatusCodes.Status200OK : StatusCodes.Status400BadRequest);
    }

    private static async Task<IResult> RemoveAsync(int id, HttpContext context, ImportJobOrchestrator jobs, CancellationToken cancellationToken) =>
        await jobs.RemoveAsync(Members.Id(context.User), id, cancellationToken) switch
        {
            null => TypedResults.NotFound(),
            false => TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "The job still reads."),
            true => TypedResults.NoContent(),
        };
}
