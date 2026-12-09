namespace RSipe.Lib.Recipes;

/// <summary>
/// A change of a variation for the coverage check: <paramref name="To"/> is the ingredient the change
/// brings in (null for a leave-out).
/// </summary>
public readonly record struct CoverageChange(VariationChangeKind Kind, int? FromLine, CoverageIngredient? To);
