namespace RSipe.Lib.Ingredients;

/// <summary>
/// What uses an ingredient, for the question before a remove: recipes (of them <see cref="FormerMemberRecipes"/> by a member
/// who left), variations (an author's or a contributed one), food rules of members and groups, and swaps on either side.
/// </summary>
public sealed record IngredientUsage(int Recipes, int FormerMemberRecipes, int Variations, int FoodRules, int Swaps);
