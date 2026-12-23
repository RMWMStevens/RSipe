namespace RSipe.Lib.Recipes;

/// <summary>
/// One version of a recipe's history, to read. <see cref="Recipe"/> is the whole recipe as it was, without photos, contributed
/// variations or translations. <see cref="Version"/> is the recipe's version now, which a restore sends back to catch a change
/// made in the meantime.
/// </summary>
public sealed record RecipeRevisionDetails(DateTime SavedAt, int Version, RecipeDetails Recipe, RecipeDiff Diff);
