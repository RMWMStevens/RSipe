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
