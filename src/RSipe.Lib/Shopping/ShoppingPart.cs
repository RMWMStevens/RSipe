using RSipe.Lib.Recipes;

namespace RSipe.Lib.Shopping;

/// <summary>What one recipe needs of an ingredient, at its servings.</summary>
public sealed record ShoppingPart(int RecipeId, string RecipeName, int Servings, YieldUnit YieldUnit, IReadOnlyList<ShoppingAmount> Amounts);
