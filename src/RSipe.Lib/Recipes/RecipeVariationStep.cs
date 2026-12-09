namespace RSipe.Lib.Recipes;

/// <summary>
/// A step of a variation. It replaces the base step at <see cref="ReplacesStep"/> (a position in the base
/// steps, from 0), or is added after the base step at <see cref="AfterStep"/> (-1 for before the first
/// step). Exactly one of the two is set. Added steps after the same base step keep the variation's order.
/// </summary>
public sealed record RecipeVariationStep(string Text, int? DurationMinutes, bool IsPrep, int? ReplacesStep, int? AfterStep);
