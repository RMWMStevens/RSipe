namespace RSipe.Lib.Recipes;

/// <summary>
/// Narrows the start screen's list to the member's own recipes or to the ones of other people, on the device, so a
/// new pick works at once, also offline, with no API call.
/// </summary>
public static class RecipeOwnerFilter
{
    /// <summary>Returns the recipes of <paramref name="recipes"/> that <paramref name="owner"/> allows, in their order.</summary>
    public static IReadOnlyList<RecipeSummary> Apply(IReadOnlyList<RecipeSummary> recipes, RecipeOwner owner) => owner switch
    {
        RecipeOwner.Mine => [.. recipes.Where(recipe => recipe.IsMine)],
        RecipeOwner.Others => [.. recipes.Where(recipe => !recipe.IsMine)],
        _ => recipes,
    };

    /// <summary>The text that keeps the pick on the device.</summary>
    public static string Key(RecipeOwner owner) => owner.ToString();

    /// <summary>The pick kept as <paramref name="text"/>, or <paramref name="fallback"/> when there is none or it is not one.</summary>
    public static RecipeOwner Parse(string? text, RecipeOwner fallback = RecipeOwner.All) =>
        Enum.TryParse<RecipeOwner>(text, ignoreCase: false, out var owner) && Enum.IsDefined(owner) ? owner : fallback;
}
