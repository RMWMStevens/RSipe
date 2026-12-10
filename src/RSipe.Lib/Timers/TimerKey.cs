namespace RSipe.Lib.Timers;

/// <summary>
/// The step a timer belongs to: a recipe, the variation it is read in and the step's number on the recipe
/// page. <paramref name="Variation"/> is the variation's number (<c>RecipeVariations.Original</c>, 0, for the
/// recipe as written; negative for a variation another member added).
/// </summary>
public readonly record struct TimerKey(int RecipeId, int Step, int Variation);
