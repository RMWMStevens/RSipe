namespace RSipe.Lib.Recipes;

/// <summary>Rewrites the text of the base steps for one variation.</summary>
public sealed class VariationText
{
    private VariationText()
    {
    }

    public static VariationText For(
        IReadOnlyList<RecipeIngredientLine> baseLines,
        IReadOnlyList<AppliedLine> lines,
        IReadOnlyList<RecipeVariationChange> changes,
        string language) => new();

    /// <summary>Returns the step as the variation reads it, or <see langword="null"/> when nothing is left of it.</summary>
    public AppliedStep? Rewrite(RecipeStep step) => new(step, false, []);
}
