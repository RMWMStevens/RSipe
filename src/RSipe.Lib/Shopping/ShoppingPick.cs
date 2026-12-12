namespace RSipe.Lib.Shopping;

/// <summary>One recipe on the shopping list, at the servings the cook picked (in the recipe's yield unit: half a batch of 25 pieces is 12.5).</summary>
public sealed record ShoppingPick(int RecipeId, decimal Servings);
