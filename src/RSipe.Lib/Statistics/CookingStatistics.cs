using System.Globalization;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Statistics;

/// <summary>
/// The answer of the statistics call: sums and recipes only, never who ate, a day or a number per person. The lists
/// by period run oldest first and end with the running one (<see cref="StatisticsPeriods"/>).
/// </summary>
/// <param name="GroupName">The caller's default group, or null when only the caller counts.</param>
/// <param name="People">How many members the numbers count, the caller included.</param>
/// <param name="RememberOn">The caller's "Remember what I ate" switch.</param>
/// <param name="HasStores">True when the caller has picked a supermarket.</param>
/// <param name="SavedCentsPerMonth">The estimated euros off per month, or null while the offers are off.</param>
public sealed record CookingStatistics(
    string? GroupName,
    int People,
    bool RememberOn,
    bool HasStores,
    int[] MealsPerMonth,
    int[] MealsPerWeek,
    int[]? SavedCentsPerMonth,
    StatisticsRecipe[] MostCooked,
    StatisticsRecipe[] BestRated);

/// <summary>A recipe in one of the two lists.</summary>
/// <param name="Times">How often it was cooked in the last 12 months.</param>
/// <param name="Stars">The caller's Would make again stars, or 0 when the caller has not rated it.</param>
public sealed record StatisticsRecipe(
    int Id,
    string Name,
    string? Language,
    string? TranslatedName,
    string? PhotoName,
    int Times,
    int Stars)
{
    /// <summary>Returns the name a reader in <paramref name="language"/> sees, as <see cref="RecipeSummary.NameIn"/> does.</summary>
    public string NameIn(string language) => RecipeSummary.NameFor(Name, Language, TranslatedName, language);
}

/// <summary>The path of the statistics API, for the server and the client.</summary>
public static class StatisticsPaths
{
    public const string Base = "/api/v1/statistics";

    /// <summary>The call with the device's day, which says which week and month run.</summary>
    public static string Of(DateOnly today) => $"{Base}?today={today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
}
