using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>What the sync must do to bring the kept copies in line with the start screen's list.</summary>
/// <param name="Fetch">The recipes to fetch: no copy yet, or a copy that is older than the list says.</param>
/// <param name="Delete">The kept copies of recipes that are not on the start screen.</param>
public sealed record RecipeCopyPlan(IReadOnlyList<int> Fetch, IReadOnlyList<int> Delete)
{
    /// <summary>
    /// Compares the fresh list with the kept copies. A copy is old when its version is lower than the list's, when the list has a
    /// translated name and the copy holds no translation yet (a translation does not change the version), or when the list's card
    /// photo is another one than the copy names (a photo change does not change the version either). A copy that is newer than
    /// the list (just saved on this device) stays.
    /// </summary>
    public static RecipeCopyPlan Of(IReadOnlyList<RecipeSummary> list, IReadOnlyDictionary<int, RecipeCopyInfo> kept)
    {
        var fetch = new List<int>();
        foreach (var recipe in list)
        {
            if (!kept.TryGetValue(recipe.Id, out var copy)
                || copy.Version < recipe.Version
                || (recipe.TranslatedName is not null && !copy.Translated)
                || recipe.PhotoName != copy.CardPhoto)
            {
                fetch.Add(recipe.Id);
            }
        }

        var listed = list.Select(recipe => recipe.Id).ToHashSet();
        return new RecipeCopyPlan(fetch, [.. kept.Keys.Where(id => !listed.Contains(id)).Order()]);
    }
}
