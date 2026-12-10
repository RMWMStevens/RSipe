namespace RSipe.Lib.Recipes;

/// <summary>The text of a recipe's source, the same in the app's source badge and on the shared page.</summary>
public static class SourceLabel
{
    /// <summary>Returns the site's name, or the brand with the product's name when there is one.</summary>
    public static string Of(RecipeDetails recipe) =>
        recipe.SourceKind == SourceKind.Product && !string.IsNullOrEmpty(recipe.SourceName)
            ? $"{recipe.SourceBrand} · {recipe.SourceName}"
            : (recipe.SourceKind == SourceKind.Product ? recipe.SourceBrand : recipe.SourceName) ?? "";
}
