namespace RSipe.Lib.Recipes;

/// <summary>
/// A step of a variation. It replaces the base step at <see cref="ReplacesStep"/> (a position in the base
/// steps, from 0), or is added after the base step at <see cref="AfterStep"/> (-1 for before the first
/// step). Exactly one of the two is set. Added steps after the same base step keep the variation's order.
/// A replacing step stands in the Prep or Cook group of the base step it replaces. In the prep-first layout an
/// added step takes the group of the place it stands in: its own <see cref="IsPrep"/> counts only where Prep
/// meets Cook (<see cref="RecipeVariations.AddedStepPicksGroup"/>), and there prep steps come before cook steps.
/// </summary>
public sealed record RecipeVariationStep(string Text, int? DurationMinutes, bool IsPrep, int? ReplacesStep, int? AfterStep);
