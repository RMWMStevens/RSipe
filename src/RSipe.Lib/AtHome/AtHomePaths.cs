namespace RSipe.Lib.AtHome;

/// <summary>The paths of the At home API, for the server and the client.</summary>
public static class AtHomePaths
{
    public const string List = "/api/v1/at-home";

    public const string Items = "/api/v1/at-home/items";

    /// <summary>The recipes that use something on the caller's list (<see cref="AtHomeRecipes"/>).</summary>
    public const string Recipes = "/api/v1/at-home/recipes";

    /// <summary>The days the items of the caller's list are planned on (<see cref="AtHomePlanned"/>).</summary>
    public const string Planned = "/api/v1/at-home/planned";

    /// <summary>The list and the marked days for the Cooked sheet of a recipe (<see cref="CookedAtHome"/>).</summary>
    public const string Cooked = "/api/v1/at-home/cooked";

    public static string CookedFor(int recipeId) => $"{Cooked}?recipe={recipeId}";

    public static string Item(int id) => $"{Items}/{id}";

    public static string Step(int id) => $"{Items}/{id}/step";

    /// <summary>The path with the group it is for; no group means the caller's own list, or the default group's where the server resolves one.</summary>
    public static string Of(string path, int? groupId) => groupId is { } group ? $"{path}?groupId={group}" : path;
}
