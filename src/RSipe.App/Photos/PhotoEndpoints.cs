using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;
using RSipe.App.Hosting;
using RSipe.App.Login;
using RSipe.App.Security;
using RSipe.App.Sharing;
using RSipe.Lib;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;
using RSipe.Lib.Sharing;
using RSipe.Lib.Text;

namespace RSipe.App.Photos;

/// <summary>
/// The photo calls. For members, under <c>/api/v1/recipes/{id}/photos</c>: <c>PUT</c> and <c>DELETE</c>
/// on <c>dish</c> or <c>box</c> (the author or the admin), <c>POST</c> on <c>box/product</c> to take the box photo from Open Food
/// Facts (the same two), and <c>GET</c> on a photo's name. The shared page's
/// photos are under <c>/r/{code}/photo/{name}</c>, with the page's limits and no account. A log line
/// names the recipe and the rule a call broke, never the photo's name or its bytes, and for the
/// shared page never the code.
/// </summary>
public static class PhotoEndpoints
{
    private const string LogCategory = "RSipe.App.Photos";
    private const string ImageType = "image/jpeg";
    private const string ImmutableForAYear = "private, max-age=31536000, immutable";

    // The most bytes an upload can hold: both versions at their limits, and the length field.
    private const int MaxBody = PhotoLimits.LargeBytes + PhotoLimits.SmallBytes + 4;

    public static IEndpointRouteBuilder MapPhotoEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // No JsonOnlyFilter: the upload is not JSON. PutAsync checks its content type instead, which
        // a form on another site can't send without asking the browser first.
        var group = endpoints.MapGroup(RecipePaths.Recipes + "/{id:int}/photos").AddEndpointFilter<RequireMemberFilter>();
        group.MapPut("{kind}", PutAsync);
        group.MapDelete("{kind}", DeleteAsync);
        // Takes no body, so the JSON-only filter lets a call without one pass and stops a form post.
        group.MapPost(PhotoPaths.FromProductSegment, PutFromProductAsync).AddEndpointFilter<JsonOnlyFilter>();
        group.MapGet("{name}", (int id, string name, HttpContext context, PhotoOrchestrator photos, ILoggerFactory loggers, CancellationToken cancellationToken) =>
            GetAsync(id, name, small: false, context, photos, loggers, cancellationToken));
        group.MapGet("{name}/small", (int id, string name, HttpContext context, PhotoOrchestrator photos, ILoggerFactory loggers, CancellationToken cancellationToken) =>
            GetAsync(id, name, small: true, context, photos, loggers, cancellationToken));

        // HEAD too, as for the page: some chat apps ask with HEAD before they fetch the image.
        endpoints.MapMethods(PhotoPaths.SharedRoute, [HttpMethods.Get, HttpMethods.Head], (string code, string name, HttpContext context, ShareOrchestrator shares, ILoggerFactory loggers, CancellationToken cancellationToken) =>
            GetSharedAsync(code, name, small: false, context, shares, loggers, cancellationToken));
        endpoints.MapMethods(PhotoPaths.SharedRoute + "/small", [HttpMethods.Get, HttpMethods.Head], (string code, string name, HttpContext context, ShareOrchestrator shares, ILoggerFactory loggers, CancellationToken cancellationToken) =>
            GetSharedAsync(code, name, small: true, context, shares, loggers, cancellationToken));
        return endpoints;
    }

    private static async Task<IResult> PutAsync(
        int id, string kind, HttpContext context, PhotoOrchestrator photos, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        if (!PhotoPaths.TryParseSegment(kind, out var photoKind))
            return TypedResults.NotFound();
        if (!string.Equals(context.Request.ContentType, PhotoLimits.BundleType, StringComparison.OrdinalIgnoreCase))
            return TypedResults.Problem(statusCode: StatusCodes.Status415UnsupportedMediaType);

        var body = await RequestBody.ReadWithinAsync(context.Request, MaxBody, cancellationToken);
        var result = body is { } bytes
            ? await photos.PutAsync(id, photoKind, bytes, Members.Id(context.User), Members.IsAdmin(context.User), cancellationToken)
            : new PhotoResult(PhotoOutcome.Invalid, Rule: PhotoRule.Bytes);
        return Respond(result, id, "save", context, loggers);
    }

    private static async Task<IResult> PutFromProductAsync(
        int id, HttpContext context, PhotoOrchestrator photos, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var result = await photos.PutFromProductAsync(id, Members.Id(context.User), Members.IsAdmin(context.User), cancellationToken);
        return Respond(result, id, "save from the product", context, loggers);
    }

    private static async Task<IResult> DeleteAsync(
        int id, string kind, HttpContext context, PhotoOrchestrator photos, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        if (!PhotoPaths.TryParseSegment(kind, out var photoKind))
            return TypedResults.NotFound();

        var outcome = await photos.RemoveAsync(id, photoKind, Members.Id(context.User), Members.IsAdmin(context.User), cancellationToken);
        return outcome == PhotoOutcome.Ok
            ? Logged(loggers, id, "remove", TypedResults.NoContent())
            : Respond(PhotoResult.Of(outcome), id, "remove", context, loggers);
    }

    private static async Task<IResult> GetAsync(
        int id, string name, bool small, HttpContext context, PhotoOrchestrator photos, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var stream = RandomName.HasShape(name) ? await photos.OpenAsync(id, name, small, Members.Id(context.User), cancellationToken) : null;
        if (stream is null)
        {
            loggers.CreateLogger(LogCategory).LogInformation("Recipe {RecipeId}: photo read refused, no such photo or recipe, or someone else's draft", id);
            return TypedResults.NotFound();
        }

        // A new photo gets a new name, so a cached answer is never stale. Set here, so the security headers keep it.
        context.Response.Headers[HeaderNames.CacheControl] = ImmutableForAYear;
        return TypedResults.Stream(stream, ImageType);
    }

    private static async Task<IResult> GetSharedAsync(
        string code, string name, bool small, HttpContext context, ShareOrchestrator shares, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        // As the page: every answer says no-store, so a stopped link is gone from every cache at once.
        context.Response.Headers.CacheControl = SecurityHeadersMiddleware.NoStore;
        var opened = await shares.OpenPhotoAsync(code, name, small, RequestInfo.ClientKey(context), cancellationToken);
        switch (opened.Outcome)
        {
            case ShareOpenOutcome.Found:
                return TypedResults.Stream(opened.Photo!, ImageType);
            case ShareOpenOutcome.TooMany:
                loggers.CreateLogger(LogCategory).LogInformation("Share photo: limit reached");
                RequestInfo.SetRetryAfter(context, opened.Wait);
                return TypedResults.StatusCode(StatusCodes.Status429TooManyRequests);
            default:
                loggers.CreateLogger(LogCategory).LogInformation("Share photo: unknown or stopped code, or no such photo");
                return TypedResults.NotFound();
        }
    }

    private static IResult Respond(PhotoResult result, int id, string action, HttpContext context, ILoggerFactory loggers)
    {
        var logger = loggers.CreateLogger(LogCategory);
        switch (result.Outcome)
        {
            case PhotoOutcome.Ok:
                return Logged(loggers, id, action, TypedResults.Json(result.Photo, RSipeJsonContext.Default.PhotoInfo));
            case PhotoOutcome.NotFound:
                logger.LogInformation("Recipe {RecipeId}: photo {Action} refused, no such recipe or someone else's draft", id, action);
                return TypedResults.NotFound();
            case PhotoOutcome.NoProductPhoto:
                logger.LogInformation("Recipe {RecipeId}: photo {Action} found no product photo", id, action);
                return TypedResults.NotFound();
            case PhotoOutcome.NotAuthor:
                logger.LogWarning("Recipe {RecipeId}: photo {Action} refused, the caller is not the author", id, action);
                return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden);
            case PhotoOutcome.TooMany:
                logger.LogWarning("Recipe {RecipeId}: photo {Action} refused, the member is over the upload limit", id, action);
                RequestInfo.SetRetryAfter(context, result.Wait);
                return TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests);
            case PhotoOutcome.DiskLow:
                logger.LogWarning("Recipe {RecipeId}: photo {Action} refused, the data disk has less than {MinFreeBytes} bytes free", id, action, PhotoOrchestrator.MinFreeBytes);
                RequestInfo.SetRetryAfter(context, result.Wait);
                return TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests);
            default:
                logger.LogWarning("Recipe {RecipeId}: photo {Action} rejected, it breaks the rule {Rule}", id, action, result.Rule);
                return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["photo"] = [result.Rule.ToString()!] });
        }
    }

    private static IResult Logged(ILoggerFactory loggers, int id, string action, IResult result)
    {
        loggers.CreateLogger(LogCategory).LogInformation("Recipe {RecipeId}: photo {Action} done", id, action);
        return result;
    }
}
