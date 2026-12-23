namespace RSipe.Lib.Shopping;

/// <summary>What <see cref="ShoppingList.Remove"/> took off the list.</summary>
/// <param name="Pick">The recipe, as it was on the list.</param>
/// <param name="Index">Its place on the list.</param>
/// <param name="Staples">The moved staples that went with the last recipe; empty for any other.</param>
public sealed record ShoppingRemoved(ShoppingPick Pick, int Index, IReadOnlyList<int> Staples);
