namespace RSipe.Lib.Recipes;

/// <summary>One version in a recipe's history: when the recipe was last changed before it was replaced (UTC), and how it differs from now.</summary>
public sealed record RecipeRevisionSummary(int Id, DateTime SavedAt, RecipeDiff Diff);
