namespace RSipe.Lib.Recipes;

/// <summary>
/// Matches a search against the recipe list kept on the device, so the start screen has name matches before the
/// server answers, and still has them when the server does not. A <see cref="RecipeSummary"/> holds the name, the
/// types, the seasons, the ready-in time, the style, the spice level, the source, the rating average, the draft flag
/// and the mine flag: no ingredients and no author id.
/// </summary>
public static class RecipeLocalSearch
{
    /// <summary>
    /// The recipes whose name holds every search word, for a query with a search text and no filter; none for any
    /// other query, because a filter cannot be checked here before the server answers. The server's first group
    /// is the same set (<see cref="RecipeSorter.NameHolds"/>), so its answer only adds cards below these.
    /// </summary>
    public static List<RecipeSummary> NameMatches(IReadOnlyList<RecipeSummary> recipes, RecipeQuery query)
    {
        var words = query.Words;
        if (words.Count == 0 || query.FilterCount > 0)
            return [];

        return [.. recipes.Where(recipe => RecipeSorter.NameHolds(recipe, words))];
    }

    /// <summary>
    /// For a search the server could not answer: the recipes that hold every search word in their name (all of them
    /// with no search text), and keep to the filters a summary can check: Type and Season (any of them), Ready in, Status,
    /// Spice at most, Easy or fancy, Rating and Source. A recipe without a ready-in time drops out when a limit is on,
    /// as on the server, and so does one without a spice level, style or rating when that filter is on. The filters that
    /// <see cref="HasUncheckedFilters"/> names are not applied. The week page's "+" sheet searches the list with it too.
    /// </summary>
    public static List<RecipeSummary> Offline(IReadOnlyList<RecipeSummary> recipes, RecipeQuery query)
    {
        var words = query.Words;
        return
        [
            .. recipes.Where(recipe =>
                (words.Count == 0 || RecipeSorter.NameHolds(recipe, words))
                && (query.Types == RecipeTypes.None || (recipe.Types & query.Types) != RecipeTypes.None)
                && (query.Seasons == RecipeSeasons.None || (recipe.Seasons & query.Seasons) != RecipeSeasons.None)
                && (query.ReadyMax is not { } longest || recipe.ReadyInMinutes <= longest)
                && (query.ReadyMin is not { } shortest || recipe.ReadyInMinutes >= shortest)
                && (query.Status == RecipeStatus.Any || recipe.IsDraft == (query.Status == RecipeStatus.Draft))
                && (query.SpiceMax == RecipeSpice.None || (recipe.Spice != RecipeSpice.None && recipe.Spice <= query.SpiceMax))
                && (query.Style == RecipeStyle.None || recipe.Style == query.Style)
                && (query.RatingMin is not { } stars || recipe.RatingAverage >= stars)
                && (query.Sources is not { Count: > 0 } sources || sources.Contains(recipe.SourceKind))),
        ];
    }

    /// <summary>
    /// The recipes that only this device has which show for <paramref name="query"/>, all of them for a query that is not
    /// active. The server never answers for them, so a filter that <see cref="HasUncheckedFilters"/> names leaves them out,
    /// except after a failed search, when the page says that some filters are off.
    /// </summary>
    public static List<RecipeSummary> OnDeviceOnly(IReadOnlyList<RecipeSummary> recipes, RecipeQuery query, bool searchFailed) =>
        searchFailed || !HasUncheckedFilters(query) ? Offline(recipes, query) : [];

    /// <summary>
    /// True when the query has a filter that <see cref="Offline"/> cannot check: One cook (a summary has no author id),
    /// Must have, Leave out, Diet and Without allergens (no ingredients), and Fits my food rules and Last cooked
    /// (neither mark is kept on the device).
    /// </summary>
    public static bool HasUncheckedFilters(RecipeQuery query) =>
        query.CookId is not null || query.With.Count > 0 || query.Without.Count > 0 || query.Fits || query.HasDietFilters
        || query.LastCooked != LastCooked.Any;
}
