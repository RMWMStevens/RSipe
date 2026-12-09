namespace RSipe.Lib.Recipes;

/// <summary>A change in a save: see <see cref="RecipeVariationChange"/>.</summary>
public sealed record RecipeVariationChangeSave(VariationChangeKind Kind, int? FromLine, RecipeIngredientSave? To);
