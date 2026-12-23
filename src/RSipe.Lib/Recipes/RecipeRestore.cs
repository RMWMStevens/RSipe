namespace RSipe.Lib.Recipes;

/// <summary>The body of a restore: the recipe's version the reader saw, as in <see cref="RecipeRevisionDetails.Version"/>.</summary>
public sealed record RecipeRestore(int Version);
