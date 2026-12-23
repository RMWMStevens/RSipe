using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// The Find page's search text, filters and results, apart from the start screen's, so Back from a recipe
/// opened on Find shows Find as it was, and the start screen's search stays as it was. One per app, in memory only.
/// </summary>
public sealed class FindSearchState : RecipeSearchState
{
    /// <summary>Which recipes the searches start from: the published ones of members outside the caller's groups.</summary>
    public override RecipeScope Scope => RecipeScope.Others;

    /// <summary>The last list of every recipe of members outside the groups, or <see langword="null"/> before the first answer. Not kept on the device.</summary>
    public IReadOnlyList<RecipeSummary>? All { get; set; }

    public override void Remove(int id)
    {
        base.Remove(id);
        All = Dropped(All, id);
    }

    public override void Forget()
    {
        base.Forget();
        All = null;
    }
}
