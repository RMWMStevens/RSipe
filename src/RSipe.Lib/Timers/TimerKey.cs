namespace RSipe.Lib.Timers;

/// <summary>The step a timer belongs to: a recipe and the step's number on the recipe page.</summary>
public readonly record struct TimerKey(int RecipeId, int Step);
