namespace RSipe.Lib.Recipes;

/// <summary>
/// A recipe as a reader of one variation sees it: the ingredient lines and the steps, in order.
/// <see cref="VariationName"/> and <see cref="Code"/> are <see langword="null"/> for the original. <see cref="SwapsMade"/>
/// lists the catalogue swaps made in the lines (empty when none).
/// </summary>
public sealed record AppliedRecipe(
    string? VariationName,
    IReadOnlyList<AppliedLine> Lines,
    IReadOnlyList<AppliedStep> Steps,
    VariationCode? Code = null,
    IReadOnlyList<Swaps.MadeSwap>? Swapped = null)
{
    /// <summary>The ingredient lines without their marks.</summary>
    public IReadOnlyList<RecipeIngredientLine> PlainLines => [.. Lines.Select(line => line.Line)];

    /// <summary>The catalogue swaps made in this recipe: one per ingredient replaced.</summary>
    public IReadOnlyList<Swaps.MadeSwap> SwapsMade => Swapped ?? [];
}
