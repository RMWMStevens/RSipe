namespace RSipe.Lib.Recipes;

/// <summary>A contributed variation on the Account page: where it is, and whether it needs an update.</summary>
public sealed record MyVariation(int Id, int RecipeId, string RecipeName, string Name, VariationCode Code, bool NeedsUpdate);
