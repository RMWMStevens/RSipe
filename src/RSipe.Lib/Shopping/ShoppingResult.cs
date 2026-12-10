namespace RSipe.Lib.Shopping;

/// <summary>The lines of the list in the order of the screen, and the staples the cook has not moved onto it.</summary>
public sealed record ShoppingResult(IReadOnlyList<ShoppingLine> Lines, IReadOnlyList<ShoppingLine> Staples);
