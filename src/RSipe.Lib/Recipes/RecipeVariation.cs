namespace RSipe.Lib.Recipes;

/// <summary>
/// A named set of changes to a recipe, applied all together; the reader picks one at a time. A change is
/// a replace (<c>FromLine</c> and <c>To</c>), a leave-out (only <c>FromLine</c>) or an add (only <c>To</c>).
/// <see cref="Code"/> says what it is for, from a fixed list.
/// </summary>
public sealed record RecipeVariation(
    string Name,
    IReadOnlyList<RecipeVariationChange> Changes,
    IReadOnlyList<RecipeVariationStep> Steps,
    VariationCode Code = VariationCode.Other);

/// <summary>
/// One change of a variation. <see cref="FromLine"/> is the position of the base ingredient line it
/// replaces or leaves out; <see cref="To"/> is the line it brings in. A replacing line takes the section of the
/// line it replaces; an added line goes at the end of its own section.
/// </summary>
public sealed record RecipeVariationChange(VariationChangeKind Kind, int? FromLine, RecipeIngredientLine? To);
