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

    /// <summary>
    /// Returns true when the button All, Mine, Others shows: <paramref name="recipes"/> holds a recipe of someone else, and the
    /// "Status" filter is not on <see cref="RecipeStatus.Draft"/>, because drafts are always the member's own.
    /// </summary>
    public static bool Offers(IReadOnlyList<RecipeSummary> recipes, RecipeStatus status) =>
        status != RecipeStatus.Draft && recipes.Any(recipe => !recipe.IsMine);

    /// <summary>
    /// Returns the pick that counts: <paramref name="pick"/> while the button shows (<see cref="Offers"/>), else
    /// <see cref="RecipeOwner.All"/>, so a kept pick can't hide a list whose button is gone.
    /// </summary>
    public static RecipeOwner Effective(IReadOnlyList<RecipeSummary> recipes, RecipeOwner pick, RecipeStatus status = RecipeStatus.Any) =>
        Offers(recipes, status) ? pick : RecipeOwner.All;

    /// <summary>Returns the value a tap on the button goes to: All, Mine, Others and back to All.</summary>
    public static RecipeOwner Next(RecipeOwner owner) => owner switch
    {
        RecipeOwner.All => RecipeOwner.Mine,
        RecipeOwner.Mine => RecipeOwner.Others,
        _ => RecipeOwner.All,
    };

    /// <summary>The text that keeps the pick on the device.</summary>
    public static string Key(RecipeOwner owner) => owner.ToString();

    /// <summary>The pick kept as <paramref name="text"/>, or <see cref="RecipeOwner.All"/> when there is none or it is not one.</summary>
    public static RecipeOwner Parse(string? text) =>
        Enum.TryParse<RecipeOwner>(text, ignoreCase: false, out var owner) && Enum.IsDefined(owner) ? owner : RecipeOwner.All;
}
