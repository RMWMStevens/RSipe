using RSipe.App.Hosting;
using RSipe.Lib.Accounts;
using RSipe.Lib.Photos;
using RSipe.Lib.Products;
using RSipe.Lib.Recipes;
using RSipe.Lib.Sharing;
using RSipe.Lib.Text;

namespace RSipe.App.Telemetry;

/// <summary>
/// Finds the request paths that hold a secret: a share link's code, a sign-in mail check's request id,
/// a photo's name and a product's barcode. Their spans, and the page of a client error report, show the route instead.
/// </summary>
public static class SecretPaths
{
    /// <summary>
    /// Returns the route to show in place of <paramref name="path"/>, or <see langword="null"/> when
    /// the path holds no secret.
    /// </summary>
    public static string? RouteOf(PathString path)
    {
        if (path.StartsWithSegments(SharePaths.Public, StringComparison.OrdinalIgnoreCase, out var shared))
        {
            // /{code}/photo/{name}, with /small after the name for the small version.
            var parts = shared.Value?.Split('/') ?? [];
            return parts.Length > 3 && Is(parts[2], "photo") ? PhotoPaths.SharedRoute + Small(parts) : SharePaths.PublicRoute;
        }

        if (path.StartsWithSegments(AccountPaths.Code, StringComparison.OrdinalIgnoreCase, out var code) && code.HasValue)
        {
            // Only the status call, not the POST to the code route itself.
            return AccountPaths.CodeStatusRoute;
        }

        // What a member scans says what they cook, so the barcode stays out of spans as it stays out of logs.
        if (path.StartsWithSegments(ProductPaths.Products, StringComparison.OrdinalIgnoreCase, out var product) && product.HasValue)
        {
            return ProductPaths.Products + "/{barcode}" + (product.Value!.EndsWith("/cooking-time", StringComparison.OrdinalIgnoreCase) ? "/cooking-time" : "");
        }

        // The product's page too: without the service worker's cache, the browser asks the server for it.
        if (path.StartsWithSegments(ClientHostingExtensions.BasePath + "/products", StringComparison.OrdinalIgnoreCase, out var page) && page.HasValue)
        {
            return ClientHostingExtensions.BasePath + "/products/{barcode}";
        }

        if (path.StartsWithSegments(RecipePaths.Recipes, StringComparison.OrdinalIgnoreCase, out var recipe))
        {
            // /{id}/photos/{name}, with /small after the name. The kinds dish and box in the same place are no secret.
            var parts = recipe.Value?.Split('/') ?? [];
            return parts.Length > 3 && Is(parts[2], "photos") && RandomName.HasShape(parts[3]) ? PhotoPaths.ImageRoute + Small(parts) : null;
        }

        return null;
    }

    // Routing matches a literal segment in any case, so the check must too.
    private static bool Is(string segment, string literal) => segment.Equals(literal, StringComparison.OrdinalIgnoreCase);

    // The segment after the name (index 4): "/small" for the small version.
    private static string Small(string[] parts) => parts.Length == 5 && Is(parts[4], "small") ? "/small" : "";
}
