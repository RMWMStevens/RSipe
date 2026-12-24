namespace RSipe.Lib.Recipes;

/// <summary>How the start screen orders the recipes. The member's pick is kept on the device.</summary>
public enum RecipeSortBy
{
    /// <summary>The recipes the member opened last first; the ones not opened in the last 12 months (once the view sweep has run) after them, newest first.</summary>
    Recent,

    /// <summary>The published date (the created date of a draft), newest first. The default.</summary>
    Newest,

    Oldest,

    /// <summary>Most views first.</summary>
    Popular,

    /// <summary>By name, A to Z.</summary>
    NameAscending,

    /// <summary>By name, Z to A.</summary>
    NameDescending,

    /// <summary>The shortest ready-in time first.</summary>
    TimeAscending,

    /// <summary>The longest ready-in time first.</summary>
    TimeDescending,

    /// <summary>
    /// Only the recipes that fit everyone eating (<see cref="RecipeSorter.Fitting"/>). What someone eating had in the
    /// last 4 weeks goes to the bottom; above it the ones fewest of them don't like first, then the best rated (no
    /// rating counts as 3), then what nobody eating has had, or had longest ago, then newest.
    /// </summary>
    Suggested,

    /// <summary>The highest rating first, then the most ratings, then newest; the recipes without a rating last.</summary>
    BestRated,
}
