using RSipe.Lib.Recipes;

namespace RSipe.Lib.Sharing;

/// <summary>The paths of the share link: the member API for the share panel, and the public page.</summary>
public static class SharePaths
{
    /// <summary>The public page of a link is <c>/r/{code}</c>.</summary>
    public const string Public = "/r";

    /// <summary>The public route as a log or trace names it, without a code.</summary>
    public const string PublicRoute = "/r/{code}";

    /// <summary>The path of the public page of the link with this code.</summary>
    public static string Page(string code) => $"{Public}/{code}";

    public static string Share(int recipeId) => $"{RecipePaths.Recipe(recipeId)}/share";

    public static string Renew(int recipeId) => $"{Share(recipeId)}/renew";
}
