using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RSipe.App.Hosting;
using RSipe.App.Login;
using RSipe.App.Security;
using RSipe.DAL;
using RSipe.Lib;
using RSipe.Lib.Import;

namespace RSipe.App.Import;

/// <summary>
/// The import API: reading a recipe page for a link (<c>POST /api/v1/import/link</c>), and the grams
/// per cup the browser needs to turn a cup into grams. Every call needs a signed-in member. Text
/// import runs in the browser and has no endpoint.
/// </summary>
public static class ImportEndpoints
{
    /// <summary>How many link imports one member may start in an hour.</summary>
    public const int LinksPerHour = 30;

    private static readonly TimeSpan LimitWindow = TimeSpan.FromHours(1);

    private const string LogCategory = "RSipe.App.Import";

    /// <summary>Registers what the import needs: the fetcher and the limits.</summary>
    public static WebApplicationBuilder AddRSipeImport(this WebApplicationBuilder builder)
    {
        builder.Services.TryAddSingleton<RequestLimits>();
        builder.Services.AddSingleton<AddressCheck>(PublicAddress.IsPublic);
        builder.Services.AddSingleton<LinkImporter>();
        return builder;
    }

    public static IEndpointRouteBuilder MapImportEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var import = endpoints.MapGroup("").AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>();
        import.MapPost(ImportPaths.Link, LinkAsync);
        import.MapGet(ImportPaths.GramsPerCup, GramsPerCupAsync);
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
            context.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
            return TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests);
        }

        var answer = await importer.ImportAsync(request.Url, cancellationToken);
        return TypedResults.Json(
            answer, RSipeJsonContext.Default.LinkImportAnswer, statusCode: answer.Reason is null ? StatusCodes.Status200OK : StatusCodes.Status400BadRequest);
    }

    private static async Task<JsonHttpResult<GramsPerCup[]>> GramsPerCupAsync(RSipeDbContext database, CancellationToken cancellationToken) =>
        TypedResults.Json(
            await database.Ingredients
                .AsNoTracking()
                .Where(ingredient => ingredient.GramsPerCup != null && ingredient.LabelsVerified)
                .OrderBy(ingredient => ingredient.Id)
                .Select(ingredient => new GramsPerCup(ingredient.Id, ingredient.GramsPerCup!.Value))
                .ToArrayAsync(cancellationToken),
            RSipeJsonContext.Default.GramsPerCupArray);
}
