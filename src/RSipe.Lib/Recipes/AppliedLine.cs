namespace RSipe.Lib.Recipes;

/// <summary>An ingredient line a reader of a variation sees.</summary>
public sealed record AppliedLine(RecipeIngredientLine Line, AppliedLineKind Kind, IngredientName? InsteadOf);
