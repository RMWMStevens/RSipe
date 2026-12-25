namespace RSipe.Lib.Shopping;

/// <summary>
/// One recipe on the shopping list, at the servings the cook picked (in the recipe's yield unit: half a batch of 25 pieces is 12.5),
/// and how the list reads the recipe.
/// </summary>
/// <param name="RecipeId">The recipe.</param>
/// <param name="Servings">The servings the cook picked.</param>
/// <param name="Variation">
/// The variation the list sums, as <see cref="Recipes.RecipeVariations"/> counts them (<see cref="Recipes.RecipeVariations.Original"/> is 0,
/// the author's start at 1, a contributed one is negative), or <see langword="null"/> for "as the recipe opens": the variation
/// that fits the member's food rules, else the recipe as written (<see cref="Food.FitVariation"/>).
/// </param>
/// <param name="VariationName">
/// The name of an author's variation, so a pick finds it again when the author moves it (<see cref="ShoppingVariation"/>).
/// <see langword="null"/> for any other pick. No food rule, swap or swapped line is ever kept.
/// </param>
/// <param name="SwapsOff">True when the cook added the recipe with the swaps off: the list sums it without swaps until it is added again.</param>
/// <param name="ShoppingDay">
/// The day the recipe is shopped for, from the week plan's shopping days (<see cref="Week.WeekShopping"/>), or
/// <see langword="null"/> for "today": an offer that ends before it is not named.
/// </param>
public sealed record ShoppingPick(int RecipeId, decimal Servings, int? Variation = null, string? VariationName = null, bool SwapsOff = false, DateOnly? ShoppingDay = null)
{
    /// <summary>True when <paramref name="other"/> puts the same on the list, whatever the shopping day of either.</summary>
    public bool ReadsAs(ShoppingPick other) => other with { ShoppingDay = ShoppingDay } == this;
}
