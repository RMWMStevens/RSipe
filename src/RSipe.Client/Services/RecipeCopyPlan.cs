using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>What the sync must do to bring the kept copies in line with the start screen's list.</summary>
/// <param name="Fetch">The recipes to fetch: no copy yet, or a copy that is older than the list says.</param>
/// <param name="Delete">The kept copies of recipes that are not on the start screen.</param>
public sealed record RecipeCopyPlan(IReadOnlyList<int> Fetch, IReadOnlyList<int> Delete)
{
    /// <summary>
    /// Compares the fresh list with the kept copies. A copy is old when its version is lower than the list's, when the list has a
    /// translated name and the copy holds no translation yet (a translation does not change the version), or when its content stamp
    /// is lower than the list's (a photo or a contributed variation changed, or a member saved a translation correction, which does not change the version either). A copy that
    /// is newer than the list (just saved on this device) stays. Personal notes change neither: a copy whose notes stamp is not the
    /// list's is fetched again, also when the copy is the newer one.
    /// </summary>
    public static RecipeCopyPlan Of(IReadOnlyList<RecipeSummary> list, IReadOnlyDictionary<int, RecipeCopyInfo> kept)
    {
        var fetch = new List<int>();
        foreach (var recipe in list)
        {
            if (!kept.TryGetValue(recipe.Id, out var copy)
                || copy.Version < recipe.Version
                || (recipe.TranslatedName is not null && !copy.Translated)
                || copy.ContentStamp < recipe.ContentStamp
                || copy.NotesStamp != recipe.NotesStamp)
            {
                fetch.Add(recipe.Id);
            }
        }

        var listed = list.Select(recipe => recipe.Id).ToHashSet();
        return new RecipeCopyPlan(fetch, [.. kept.Keys.Where(id => !listed.Contains(id)).Order()]);
    }
}
