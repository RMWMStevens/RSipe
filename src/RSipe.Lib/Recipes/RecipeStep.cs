namespace RSipe.Lib.Recipes;

/// <summary>A step of a recipe.</summary>
public sealed record RecipeStep(string Text, int? DurationMinutes, bool IsPrep);
