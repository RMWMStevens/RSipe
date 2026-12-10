namespace RSipe.Lib.Recipes;

/// <summary>
/// A step of a variation. It replaces the base step at <see cref="ReplacesStep"/> (a position in the base
/// steps, from 0), or is added after the base step at <see cref="AfterStep"/> (-1 for before the first
/// step). Exactly one of the two is set. Added steps after the same base step keep the variation's order.
/// A replacing step stands in the Prep or Cook group of the base step it replaces: its own <see cref="IsPrep"/> counts only for an added step.
/// </summary>
public sealed record RecipeVariationStep(string Text, int? DurationMinutes, bool IsPrep, int? ReplacesStep, int? AfterStep);
