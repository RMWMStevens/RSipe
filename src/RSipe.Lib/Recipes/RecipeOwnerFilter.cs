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

    /// <summary>Returns true when <paramref name="recipes"/> holds a recipe of someone else: only then do the chips All, Mine and Others show.</summary>
    public static bool HasOthers(IReadOnlyList<RecipeSummary> recipes) => recipes.Any(recipe => !recipe.IsMine);

    /// <summary>
    /// Returns the pick that counts for <paramref name="recipes"/>: <paramref name="pick"/> while the list holds a recipe of
    /// someone else, else <see cref="RecipeOwner.All"/>, so a kept pick can't hide a list whose chips are gone.
    /// </summary>
    public static RecipeOwner Effective(IReadOnlyList<RecipeSummary> recipes, RecipeOwner pick) =>
        HasOthers(recipes) ? pick : RecipeOwner.All;

    /// <summary>The text that keeps the pick on the device.</summary>
    public static string Key(RecipeOwner owner) => owner.ToString();

    /// <summary>The pick kept as <paramref name="text"/>, or <see cref="RecipeOwner.All"/> when there is none or it is not one.</summary>
    public static RecipeOwner Parse(string? text) =>
        Enum.TryParse<RecipeOwner>(text, ignoreCase: false, out var owner) && Enum.IsDefined(owner) ? owner : RecipeOwner.All;
}
