namespace RSipe.Lib.Recipes;

/// <summary>
/// A piece of a step text, and the ingredient lines whose amounts show right after it. Without
/// <paramref name="Lines"/> nothing follows the text.
/// </summary>
public sealed record StepPiece(string Text, IReadOnlyList<RecipeIngredientLine> Lines);
