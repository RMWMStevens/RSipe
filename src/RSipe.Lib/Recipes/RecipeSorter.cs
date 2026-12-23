using RSipe.Lib.Text;

namespace RSipe.Lib.Recipes;

/// <summary>
/// Orders the recipe list on the device, so a new pick re-orders at once, also offline, with no API
/// call. The API's own order is newest first.
/// </summary>
public static class RecipeSorter
{
    /// <summary>
    /// Returns <paramref name="recipes"/> in the order of <paramref name="sort"/>. Recipes without the value
    /// the order is about (no ready-in time, no view, no rating, not opened in the last 12 months) come last, and ties
    /// are newest first. With search <paramref name="words"/>, the recipes whose name holds every word come
    /// first, and the order applies inside each group, as the server groups a search. <paramref name="today"/> is the
    /// day "Suggested" counts the last 4 weeks from; without it no recipe counts as had lately.
    /// </summary>
    public static List<RecipeSummary> Order(IEnumerable<RecipeSummary> recipes, RecipeSortBy sort, IReadOnlyList<string>? words = null, DateOnly today = default)
    {
        var hasWords = words is { Count: > 0 };
        var grouped = recipes.OrderBy(recipe => hasWords && !NameHolds(recipe, words!) ? 1 : 0);
        var ordered = sort switch
        {
            RecipeSortBy.Oldest => grouped.ThenBy(recipe => recipe.ListedAt).ThenBy(recipe => recipe.Id),
            RecipeSortBy.Recent => grouped.ThenByDescending(recipe => recipe.LastOpenedAt),
            RecipeSortBy.Popular => grouped.ThenByDescending(recipe => recipe.Views),
            RecipeSortBy.NameAscending => grouped.ThenBy(recipe => TextNormalizer.Normalize(recipe.Name), StringComparer.Ordinal),
            RecipeSortBy.NameDescending => grouped.ThenByDescending(recipe => TextNormalizer.Normalize(recipe.Name), StringComparer.Ordinal),
            RecipeSortBy.TimeAscending => grouped.ThenBy(recipe => recipe.ReadyInMinutes is null).ThenBy(recipe => recipe.ReadyInMinutes),
            RecipeSortBy.TimeDescending => grouped.ThenBy(recipe => recipe.ReadyInMinutes is null).ThenByDescending(recipe => recipe.ReadyInMinutes),
            // What someone eating had in the last 4 weeks goes to the bottom; above it fewest dislikes, then the best
            // rated (a recipe without a rating counts as 3 stars), then never had or longest ago.
            RecipeSortBy.Suggested => grouped
                .ThenBy(recipe => HadLately(recipe.LastDayEaten, today))
                .ThenBy(recipe => recipe.Dislikes)
                .ThenByDescending(recipe => recipe.RatingAverage ?? 3.0)
                .ThenBy(recipe => recipe.LastDayEaten),
            RecipeSortBy.BestRated => grouped
                .ThenBy(recipe => recipe.RatingAverage is null)
                .ThenByDescending(recipe => recipe.RatingAverage)
                .ThenByDescending(recipe => recipe.RatingCount),
            _ => grouped,
        };

        // Oldest is the reverse of this tie order, so it has its own above.
        return (sort == RecipeSortBy.Oldest ? ordered : ordered.ThenByDescending(recipe => recipe.ListedAt).ThenByDescending(recipe => recipe.Id)).ToList();
    }

    /// <summary>
    /// The recipes that fit everyone eating, as the "Fits" filter keeps them: nothing in them breaks a rule, or a swap
    /// fits each line that does. For <see cref="RecipeSortBy.Suggested"/>. Only for a list the server answered: the copy
    /// on the device has no marks, so every recipe would pass.
    /// </summary>
    public static List<RecipeSummary> Fitting(IEnumerable<RecipeSummary> recipes) =>
        [.. recipes.Where(recipe => !recipe.BreaksRules || recipe.FitsWithSwaps)];

    /// <summary>The days "Suggested" counts as "had in the last 4 weeks".</summary>
    public const int HadLatelyDays = 28;

    // True when someone eating had the recipe on a day inside the last 4 weeks. Without a today no day counts, so a
    // list without the server's answer keeps its old order.
    private static bool HadLately(DateOnly? lastDayEaten, DateOnly today) =>
        today != default && lastDayEaten is { } day && day >= today.AddDays(-HadLatelyDays);

    /// <summary>True when the normalized name holds every one of the normalized search <paramref name="words"/>.</summary>
    public static bool HoldsEveryWord(string name, IReadOnlyList<string> words)
    {
        var normalized = TextNormalizer.Normalize(name);
        return words.All(word => normalized.Contains(word, StringComparison.Ordinal));
    }

    /// <summary>True when the recipe's name, or the machine translation of it, holds every search word.</summary>
    public static bool NameHolds(RecipeSummary recipe, IReadOnlyList<string> words) =>
        HoldsEveryWord(recipe.Name, words) || (recipe.TranslatedName is { } translated && HoldsEveryWord(translated, words));

    /// <summary>The text that keeps the pick on the device.</summary>
    public static string Key(RecipeSortBy sort) => sort.ToString();

    /// <summary>Returns the pick kept as <paramref name="text"/>, or <paramref name="fallback"/> for none or a text of another version.</summary>
    public static RecipeSortBy Parse(string? text, RecipeSortBy fallback) =>
        Enum.TryParse<RecipeSortBy>(text, ignoreCase: false, out var sort) && Enum.IsDefined(sort) ? sort : fallback;
}
