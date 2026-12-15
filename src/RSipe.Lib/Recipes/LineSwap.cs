namespace RSipe.Lib.Recipes;

/// <summary>What a catalogue swap changed in a line: the line as the recipe, or the variation, had it, and the swap's tip.</summary>
public sealed record LineSwap(RecipeIngredientLine Was, string? Tip);
