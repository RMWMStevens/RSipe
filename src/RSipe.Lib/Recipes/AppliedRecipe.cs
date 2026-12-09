namespace RSipe.Lib.Recipes;

/// <summary>How an ingredient line of a variation came to be.</summary>
public enum AppliedLineKind
{
    /// <summary>A line of the recipe, as the author wrote it.</summary>
    Base,

    /// <summary>A line that takes the place of a base line: <see cref="AppliedLine.InsteadOf"/> is the ingredient it replaces.</summary>
    Replaced,

    /// <summary>A line the variation adds.</summary>
    Added,
}

/// <summary>An ingredient line a reader of a variation sees.</summary>
public sealed record AppliedLine(RecipeIngredientLine Line, AppliedLineKind Kind, IngredientName? InsteadOf);

/// <summary>
/// A word that a variation swapped into a step's text: <see cref="Start"/> and <see cref="Length"/> are
/// the characters of the step's (changed) text, and <see cref="InsteadOf"/> is the name it replaces.
/// </summary>
public readonly record struct StepSwap(int Start, int Length, string InsteadOf);

/// <summary>
/// A step a reader of a variation sees. <see cref="OwnStep"/> is true for a step of the variation itself
/// (added, or replacing a base step); <see cref="Swaps"/> are the words swapped into a base step's text.
/// </summary>
public sealed record AppliedStep(RecipeStep Step, bool OwnStep, IReadOnlyList<StepSwap> Swaps);

/// <summary>
/// A recipe as a reader of one variation sees it: the ingredient lines and the steps, in order.
/// <see cref="VariationName"/> is empty for the original.
/// </summary>
public sealed record AppliedRecipe(string? VariationName, IReadOnlyList<AppliedLine> Lines, IReadOnlyList<AppliedStep> Steps)
{
    /// <summary>The steps without their marks, for code that works on <see cref="RecipeStep"/>.</summary>
    public IReadOnlyList<RecipeStep> PlainSteps => [.. Steps.Select(step => step.Step)];

    /// <summary>The ingredient lines without their marks.</summary>
    public IReadOnlyList<RecipeIngredientLine> PlainLines => [.. Lines.Select(line => line.Line)];
}
