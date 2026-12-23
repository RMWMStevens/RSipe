namespace RSipe.Lib.Recipes;

/// <summary>The ratings of a recipe as one reader gets them (<c>docs/features/ratings.md</c>).</summary>
/// <param name="WouldMakeAgainAverage">The average of Would make again over all members, with one decimal. This is the recipe's one number.</param>
/// <param name="Count">The number of ratings, over all members.</param>
/// <param name="TasteAverage">The average of the Taste row over the ratings that filled it, or <see langword="null"/> when none did. The same for the other rows.</param>
/// <param name="Stars">
/// The stars the reader may see: their own first, then those of the members who share an accepted group with them, by name.
/// The other members count only in the averages and the count.
/// </param>
public sealed record RecipeRatingsView(
    double WouldMakeAgainAverage,
    int Count,
    double? TasteAverage,
    double? TimeRightAverage,
    double? EaseAverage,
    IReadOnlyList<RecipeRatingStar> Stars);
