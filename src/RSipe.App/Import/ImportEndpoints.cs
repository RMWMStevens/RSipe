using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using RSipe.App.Hosting;
using RSipe.App.Login;
using RSipe.App.Recipes;
using RSipe.App.Security;
using RSipe.Lib;
using RSipe.Lib.Import;

namespace RSipe.App.Import;

/// <summary>
/// The import API: reading a recipe page for a link (<c>POST /api/v1/import/link</c>), and the grams
/// per cup the browser needs to turn a cup into grams. Every call needs a signed-in member. Pasted text
/// goes to <see cref="AiImportEndpoints"/>; photos to <see cref="ImportJobEndpoints"/>.
/// </summary>
public static class ImportEndpoints
{
    /// <summary>How many link imports one member may start in an hour.</summary>
    public const int LinksPerHour = 30;

    private static readonly TimeSpan LimitWindow = TimeSpan.FromHours(1);

    private const string LogCategory = "RSipe.App.Import";

    /// <summary>
    /// Registers what the import needs: the link fetcher with its address check, the AI budget, and the import jobs (queue,
    /// orchestrator, workers and daily sweep). The limits are <c>AddRSipeLogin</c>'s.
    /// </summary>
    public static WebApplicationBuilder AddRSipeImport(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<AddressCheck>(PublicAddress.MayConnect);
        builder.Services.AddSingleton<LinkImporter>();
        builder.Services.AddSingleton<AiImportBudget>();
        builder.Services.AddSingleton<ImportJobQueue>();
        builder.Services.AddScoped<ImportJobOrchestrator>();
        builder.Services.AddHostedService<ImportJobService>();
        builder.Services.AddSingleton<ImportJobSweepService>();
        builder.Services.AddHostedService(provider => provider.GetRequiredService<ImportJobSweepService>());
        return builder;
    }

    public static IEndpointRouteBuilder MapImportEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var import = endpoints.MapGroup("").AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>();
        import.MapPost(ImportPaths.Link, LinkAsync);
        import.MapGet(ImportPaths.GramsPerCup, GramsPerCupAsync);
        endpoints.MapAiImportEndpoints();
        endpoints.MapImportJobEndpoints();
        return endpoints;
    }

    private static async Task<IResult> LinkAsync(
        HttpContext context, LinkImporter importer, RequestLimits limits, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.LinkImportRequest, cancellationToken);
        if (request is null)
        {
            loggers.CreateLogger(LogCategory).LogInformation("Import link: body rejected, it is not a link in JSON");
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not a link in JSON.");
        }

        var key = "import-link:" + Members.Id(context.User).ToString(CultureInfo.InvariantCulture);
        if (limits.TryCount(key, LinksPerHour, LimitWindow) is { } wait)
        {
            loggers.CreateLogger(LogCategory).LogInformation("Import link: over the hourly limit");
            RequestInfo.SetRetryAfter(context, wait);
            return TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests);
        }

        var answer = await importer.ImportAsync(request.Url, cancellationToken);
        return TypedResults.Json(
            answer, RSipeJsonContext.Default.LinkImportAnswer, statusCode: answer.Reason is null ? StatusCodes.Status200OK : StatusCodes.Status400BadRequest);
    }

    private static async Task<JsonHttpResult<GramsPerCup[]>> GramsPerCupAsync(RecipeOrchestrator recipes, CancellationToken cancellationToken) =>
        TypedResults.Json(await recipes.ListGramsPerCupAsync(cancellationToken), RSipeJsonContext.Default.GramsPerCupArray);
}
