namespace RSipe.Lib.Recipes;

/// <summary>
/// A step a reader of a variation sees. <see cref="OwnStep"/> is true for a step of the variation itself
/// (added, or replacing a base step); <see cref="Swaps"/> are the words swapped into a base step's text.
/// </summary>
public sealed record AppliedStep(RecipeStep Step, bool OwnStep, IReadOnlyList<StepSwap> Swaps);
