namespace RSipe.Lib.Recipes;

/// <summary>
/// One thing a contributed variation points at that the recipe does not have: a change (<see cref="Change"/>, its
/// place in the variation's changes) with the base line it was made for (<see cref="WasLine"/>), or a step
/// (<see cref="Step"/>) with the text of the base step it was made for (<see cref="WasStep"/>).
/// </summary>
public sealed record ContributedProblem(int? Change, int? Step, RecipeIngredientLine? WasLine, string? WasStep);
