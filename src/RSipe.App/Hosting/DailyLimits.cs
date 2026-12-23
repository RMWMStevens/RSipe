namespace RSipe.App.Hosting;

/// <summary>What one member may add in any 24 hours. Counted in <see cref="RequestLimits"/>, so a restart empties the counts.</summary>
public static class DailyLimits
{
    public const int NewRecipes = 100;
    public const int NewVariations = 50;
    public const int NewGroups = 20;
    public const int Invitations = 50;
    public const int Photos = 60;
    public const int TranslationCorrections = 100;

    /// <summary>
    /// Counts one <paramref name="what"/> of <paramref name="member"/> and returns <see langword="null"/>, or how long
    /// to wait when the member made <paramref name="limit"/> in the last 24 hours.
    /// </summary>
    public static TimeSpan? TryCountDay(this RequestLimits limits, string what, int member, int limit) =>
        limits.TryCount($"{what}-day:{member}", limit, TimeSpan.FromDays(1));
}
