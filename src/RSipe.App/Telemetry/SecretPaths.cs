using RSipe.Lib.Accounts;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;
using RSipe.Lib.Sharing;
using RSipe.Lib.Text;

namespace RSipe.App.Telemetry;

/// <summary>
/// Finds the request paths that hold a secret: a share link's code, a sign-in mail check's request id
/// and a photo's name. Their spans show the route instead.
/// </summary>
internal static class SecretPaths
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
            return parts is [_, _, "photo", _, ..] ? PhotoPaths.SharedRoute + Small(parts, 4) : SharePaths.PublicRoute;
        }

        if (path.StartsWithSegments(AccountPaths.Code, StringComparison.OrdinalIgnoreCase, out var code) && code.HasValue)
        {
            // Only the status call, not the POST to the code route itself.
            return AccountPaths.CodeStatusRoute;
        }

        if (path.StartsWithSegments(RecipePaths.Recipes, StringComparison.OrdinalIgnoreCase, out var recipe))
        {
            // /{id}/photos/{name}, with /small after the name. The kinds dish and box in the same place are no secret.
            var parts = recipe.Value?.Split('/') ?? [];
            return parts is [_, _, "photos", var name, ..] && RandomName.HasShape(name) ? PhotoPaths.ImageRoute + Small(parts, 4) : null;
        }

        return null;
    }

    private static string Small(string[] parts, int index) => parts.Length == index + 1 && parts[index] == "small" ? "/small" : "";
}
