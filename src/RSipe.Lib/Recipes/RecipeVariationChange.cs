namespace RSipe.Lib.Recipes;

/// <summary>
/// One change of a variation. <see cref="FromLine"/> is the position of the base ingredient line it
/// replaces or leaves out; <see cref="To"/> is the line it brings in. A replacing line takes the section of the
/// line it replaces; a line the variation adds goes at the end of its own section.
/// </summary>
public sealed record RecipeVariationChange(VariationChangeKind Kind, int? FromLine, RecipeIngredientLine? To);
