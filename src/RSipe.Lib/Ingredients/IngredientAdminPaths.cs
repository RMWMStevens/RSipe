namespace RSipe.Lib.Ingredients;

/// <summary>The addresses of the admin's ingredient calls. The members' catalogue is <c>RecipePaths.Ingredients</c>.</summary>
public static class IngredientAdminPaths
{
    public const string Ingredients = "/api/v1/admin/ingredients";

    public static string Ingredient(int id) => $"{Ingredients}/{id}";

    /// <summary>The address of the search of NEVO foods by Dutch or English name.</summary>
    public static string NevoSearch(string query) => $"{Ingredients}/nevo?q={Uri.EscapeDataString(query)}";

    public static string Usage(int id) => $"{Ingredients}/{id}/usage";

    /// <summary>The address of a remove. Without <paramref name="replaceWith"/> it works only for an ingredient nothing uses.</summary>
    public static string Remove(int id, params int[] replaceWith) =>
        replaceWith.Length == 0 ? Ingredient(id) : $"{Ingredient(id)}?{string.Join('&', replaceWith.Select(part => $"replaceWith={part}"))}";
}
