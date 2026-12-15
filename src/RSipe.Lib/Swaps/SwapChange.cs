using RSipe.Lib.Recipes;

namespace RSipe.Lib.Swaps;

/// <summary>What the admin can change on a swap: not its pair, which is what makes it that swap.</summary>
public sealed record SwapChange(decimal Factor, Unit? Unit, string? TipNl, string? TipEn);
