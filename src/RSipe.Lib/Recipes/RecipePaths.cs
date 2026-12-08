namespace RSipe.Lib.Recipes;

/// <summary>The paths of the recipe API, for the server and the client.</summary>
public static class RecipePaths
{
    public const string Recipes = "/api/v1/recipes";
    public const string Ingredients = "/api/v1/ingredients";
    public const string Cooks = "/api/v1/recipes/cooks";

    public static string Recipe(int id) => $"{Recipes}/{id}";

    public static string Publish(int id) => $"{Recipes}/{id}/publish";
}
