namespace RSipe.Lib.Recipes;

/// <summary>A variation in a save: the same as <see cref="RecipeVariation"/>, with its new lines as in <see cref="RecipeIngredientSave"/>.</summary>
public sealed record RecipeVariationSave(
    string Name,
    IReadOnlyList<RecipeVariationChangeSave> Changes,
    IReadOnlyList<RecipeVariationStep> Steps,
    VariationCode Code = VariationCode.Other);

/// <summary>A change in a save: see <see cref="RecipeVariationChange"/>.</summary>
public sealed record RecipeVariationChangeSave(VariationChangeKind Kind, int? FromLine, RecipeIngredientSave? To);
