using RSipe.Lib.Recipes;
using RSipe.Lib.Sharing;

namespace RSipe.Lib.Photos;

/// <summary>The paths of the photo calls, for the server and the client.</summary>
public static class PhotoPaths
{
    /// <summary>The route segment of a kind: <c>dish</c> or <c>box</c>.</summary>
    public static string Segment(PhotoKind kind) => kind == PhotoKind.Box ? "box" : "dish";

    /// <summary>Returns the kind a route segment names, or <see langword="false"/>.</summary>
    public static bool TryParseSegment(string? segment, out PhotoKind kind)
    {
        kind = PhotoKind.Dish;
        switch (segment)
        {
            case "dish":
                return true;
            case "box":
                kind = PhotoKind.Box;
                return true;
            default:
                return false;
        }
    }

    /// <summary>The path to add, replace or remove a recipe's photo of this kind.</summary>
    public static string Upload(int recipeId, PhotoKind kind) => $"{RecipePaths.Recipe(recipeId)}/photos/{Segment(kind)}";

    /// <summary>The path of a stored photo, for a signed-in member. The name changes with each new photo.</summary>
    public static string Image(int recipeId, string name, bool small = false) =>
        $"{RecipePaths.Recipe(recipeId)}/photos/{name}{(small ? "/small" : "")}";

    /// <summary>The path of a photo on the shared page of the link with this code.</summary>
    public static string Shared(string code, string name, bool small = false) =>
        $"{SharePaths.Page(code)}/photo/{name}{(small ? "/small" : "")}";

    /// <summary>Returns <see langword="true"/> for text that has the shape of a photo's name.</summary>
    public static bool HasNameShape(string? name) =>
        name is { Length: PhotoLimits.NameLength } && name.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');
}
