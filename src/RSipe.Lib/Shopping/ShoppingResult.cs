namespace RSipe.Lib.Shopping;

/// <summary>
/// The lines of the list in the order of the screen, the staples the cook has not moved onto it, and the
/// ingredients the list leaves out because they are at home (<see cref="ShoppingCovered"/>).
/// </summary>
public sealed record ShoppingResult(
    IReadOnlyList<ShoppingLine> Lines,
    IReadOnlyList<ShoppingLine> Staples,
    IReadOnlyList<ShoppingCovered> Covered);
