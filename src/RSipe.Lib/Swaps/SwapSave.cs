using RSipe.Lib.Recipes;

namespace RSipe.Lib.Swaps;

/// <summary>A new swap: the pair, and what a change needs.</summary>
public sealed record SwapSave(int FromIngredientId, int ToIngredientId, decimal Factor, Unit? Unit, string? TipNl, string? TipEn);
