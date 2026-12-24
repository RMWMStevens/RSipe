namespace RSipe.App.Recipes;

/// <summary>
/// How long a member's views are kept, one place for the sweep and for "Popular", and how long the cooked rows are
/// kept: the same window serves both, so shortening it for views deletes cooked rows too. A view row with a <c>Day</c>
/// before the cutoff is out of the window: the sweep folds it into the recipe's <c>OlderViews</c> and deletes it, and
/// "Popular" does not count it, also before the sweep ran. See docs/features/pins-and-views.md and
/// docs/features/cooked-meals.md.
/// </summary>
public static class ViewRetention
{
    public const int Months = 12;

    /// <summary>The first day inside the window: today (UTC) 12 months back.</summary>
    public static DateOnly Cutoff(TimeProvider clock) => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddMonths(-Months);
}
