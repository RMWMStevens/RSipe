namespace RSipe.Lib.Shopping;

/// <summary>One recipe on the shopping list, at the servings the cook picked.</summary>
public sealed record ShoppingPick(int RecipeId, int Servings);
