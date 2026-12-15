namespace RSipe.Lib.Recipes;

/// <summary>
/// An ingredient line a reader of a variation sees. <paramref name="Swap"/> is set for a line that a catalogue swap made
/// (<see cref="Swaps.RecipeSwaps"/>): it holds the line as it was before the swap.
/// </summary>
public sealed record AppliedLine(RecipeIngredientLine Line, AppliedLineKind Kind, IngredientName? InsteadOf, LineSwap? Swap = null);
