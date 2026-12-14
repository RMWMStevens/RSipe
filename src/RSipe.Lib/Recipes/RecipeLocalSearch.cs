namespace RSipe.Lib.Recipes;

/// <summary>
/// Matches a search against the recipe list kept on the device, so the start screen has name matches before the
/// server answers, and still has them when the server does not. A <see cref="RecipeSummary"/> holds the name, the
/// types, the ready-in time and the mine flag only: no ingredients and no author id.
/// </summary>
public static class RecipeLocalSearch
{
    /// <summary>
    /// The recipes whose name holds every search word, for a query with a search text and no filter; none for any
    /// other query, because a filter cannot be checked here before the server answers. The server's first group
    /// is the same set (<see cref="RecipeSorter.HoldsEveryWord"/>), so its answer only adds cards below these.
    /// </summary>
    public static List<RecipeSummary> NameMatches(IReadOnlyList<RecipeSummary> recipes, RecipeQuery query)
    {
        var words = query.Words;
        if (words.Count == 0 || query.FilterCount > 0)
            return [];

        return [.. recipes.Where(recipe => RecipeSorter.HoldsEveryWord(recipe.Name, words))];
    }

    /// <summary>
    /// For a search the server could not answer: the recipes that hold every search word in their name (all of them
    /// with no search text), and keep to the filters a summary can check: Type (any of them), Ready in and Mine.
    /// A recipe without a ready-in time drops out when a limit is on, as on the server. The filters that
    /// <see cref="HasUncheckedFilters"/> names are not applied.
    /// </summary>
    public static List<RecipeSummary> Offline(IReadOnlyList<RecipeSummary> recipes, RecipeQuery query)
    {
        var words = query.Words;
        return
        [
            .. recipes.Where(recipe =>
                (words.Count == 0 || RecipeSorter.HoldsEveryWord(recipe.Name, words))
                && (!query.Mine || recipe.IsMine)
                && (query.Types == RecipeTypes.None || (recipe.Types & query.Types) != RecipeTypes.None)
                && (query.ReadyMax is not { } longest || recipe.ReadyInMinutes <= longest)
                && (query.ReadyMin is not { } shortest || recipe.ReadyInMinutes >= shortest)),
        ];
    }

    /// <summary>
    /// True when the query has a filter that <see cref="Offline"/> cannot check: One cook (a summary has no author id),
    /// Must have and Leave out (no ingredients) and Fits my food rules (the flag is not kept on the device).
    /// </summary>
    public static bool HasUncheckedFilters(RecipeQuery query) =>
        (query.CookId is not null && !query.Mine) || query.With.Count > 0 || query.Without.Count > 0 || query.Fits;
}
