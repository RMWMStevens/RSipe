using RSipe.App.Hosting;
using RSipe.App.Login;
using RSipe.App.Security;
using RSipe.Lib;
using RSipe.Lib.Products;

namespace RSipe.App.Products;

/// <summary>
/// The product calls, under <c>/api/v1/products/{barcode}</c>: <c>GET</c> the box (name, brand and allergens from Open Food Facts,
/// the shared cooking time, the recipes of the box) and <c>PUT .../cooking-time</c>. Every call needs a signed-in member. A log line
/// names the outcome only, never the barcode: what a member scans says what they cook.
/// </summary>
public static class ProductEndpoints
{
    private const string LogCategory = "RSipe.App.Products";

    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(ProductPaths.Products).AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>();
        group.MapGet("{barcode}", GetAsync);
        group.MapPut("{barcode}/cooking-time", SetTimeAsync);
        return endpoints;
    }

    private static async Task<IResult> GetAsync(
        string barcode, HttpContext context, ProductOrchestrator products, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var result = await products.GetAsync(barcode, Members.Id(context.User), cancellationToken);
        if (result.Outcome != ProductOutcome.Ok)
            return Refused(result, "lookup", context, loggers);

        loggers.CreateLogger(LogCategory).LogInformation(
            "Product lookup done: found {Found}, details unavailable {Unavailable}", result.Details!.Found, result.Details.DetailsUnavailable);
        return TypedResults.Json(result.Details, RSipeJsonContext.Default.ProductDetails);
    }

    private static async Task<IResult> SetTimeAsync(
        string barcode, HttpContext context, ProductOrchestrator products, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var save = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.ProductTimeSave, cancellationToken);
        if (save is null)
        {
            loggers.CreateLogger(LogCategory).LogInformation("Product time: body rejected, it is not minutes in JSON");
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The body is not minutes in JSON.");
        }

        var result = await products.SetTimeAsync(barcode, save, Members.Id(context.User), cancellationToken);
        if (result.Outcome != ProductOutcome.Ok)
            return Refused(result, "time", context, loggers);

        loggers.CreateLogger(LogCategory).LogInformation("Product time saved");
        return TypedResults.NoContent();
    }

    private static IResult Refused(ProductResult result, string action, HttpContext context, ILoggerFactory loggers)
    {
        var logger = loggers.CreateLogger(LogCategory);
        if (result.Outcome == ProductOutcome.TooMany)
        {
            logger.LogWarning("Product {Action} refused, the member is over the limit", action);
            RequestInfo.SetRetryAfter(context, result.Wait);
            return TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests);
        }

        logger.LogInformation("Product {Action} rejected: {Outcome}", action, result.Outcome);
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: result.Outcome switch
        {
            ProductOutcome.InvalidBarcode => "The barcode is not an EAN-13, EAN-8, UPC-A or UPC-E with a valid check digit.",
            ProductOutcome.ContactInName => "The name may hold no link, email address or phone number.",
            _ => $"The cooking time is 1 to {ProductRules.MinutesMax} minutes, and the name at most {ProductRules.NameMax} characters, with no control character such as a line break.",
        });
    }
}
