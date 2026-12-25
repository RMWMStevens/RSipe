namespace RSipe.Lib.Recipes;

/// <summary>
/// The "Last cooked" filter of a <see cref="RecipeQuery"/>. It looks at the cooked rows of all the people eating
/// together: one row of one of them is enough to leave a recipe out. A person whose "Remember what I ate" switch is off
/// has no rows.
/// </summary>
public enum LastCooked
{
    /// <summary>No filter.</summary>
    Any,

    /// <summary>Nobody eating had it in the last 4 weeks: the border "Suggested" uses (<see cref="RecipeSorter.HadLatelyDays"/>).</summary>
    NotInFourWeeks,

    /// <summary>Nobody eating has a kept row of it. Rows are kept for 12 months, so it means "not in the last 12 months".</summary>
    Never,
}
