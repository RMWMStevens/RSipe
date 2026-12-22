namespace RSipe.Lib.Recipes;

/// <summary>The seasons and special days in the order the screens show them.</summary>
public static class RecipeSeasonOrder
{
    /// <summary>Every season, then every special day.</summary>
    public static readonly IReadOnlyList<RecipeSeasons> All =
    [
        RecipeSeasons.Spring, RecipeSeasons.Summer, RecipeSeasons.Autumn, RecipeSeasons.Winter,
        RecipeSeasons.Easter, RecipeSeasons.Sinterklaas, RecipeSeasons.Christmas, RecipeSeasons.NewYearsEve,
    ];

    /// <summary>Every defined value together: a value with any other bit is not a valid set of seasons.</summary>
    public const RecipeSeasons Defined = RecipeSeasons.Spring | RecipeSeasons.Summer | RecipeSeasons.Autumn | RecipeSeasons.Winter |
        RecipeSeasons.Easter | RecipeSeasons.Sinterklaas | RecipeSeasons.Christmas | RecipeSeasons.NewYearsEve;

    /// <summary>Returns the values in <paramref name="seasons"/>, in the order of <see cref="All"/>.</summary>
    public static IEnumerable<RecipeSeasons> Split(RecipeSeasons seasons) => All.Where(season => seasons.HasFlag(season));
}
