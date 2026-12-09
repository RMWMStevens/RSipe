using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// A variation as the editor holds it. Its changes and steps point at the recipe's own lines and steps
/// by reference, so they follow a line or a step that moves. <see cref="RecipeEditor.ToSave"/> turns
/// the references into positions.
/// </summary>
public sealed class VariationDraft
{
    private static int _nextKey;

    /// <summary>A number that stays with the variation, for the element ids of the editor.</summary>
    public int Key { get; } = Interlocked.Increment(ref _nextKey);

    public string Name { get; set; } = "";

    public VariationCode Code { get; set; }

    public List<ChangeDraft> Changes { get; } = [];

    public List<VariationStepDraft> Steps { get; } = [];
}

/// <summary>
/// One change of a variation. <see cref="From"/> is the line of the recipe that is replaced or left out,
/// <see cref="To"/> the line that replaces it or is added.
/// </summary>
public sealed class ChangeDraft(VariationChangeKind kind, LineDraft? from, LineDraft? to)
{
    public VariationChangeKind Kind { get; } = kind;

    public LineDraft? From { get; } = from;

    public LineDraft? To { get; set; } = to;
}

/// <summary>
/// A step of a variation: it replaces <see cref="Replaces"/>, or comes after <see cref="After"/>. With
/// neither it comes before the first step.
/// </summary>
public sealed class VariationStepDraft(StepDraft step, StepDraft? replaces, StepDraft? after)
{
    public StepDraft Step { get; } = step;

    public StepDraft? Replaces { get; } = replaces;

    public StepDraft? After { get; set; } = after;
}
