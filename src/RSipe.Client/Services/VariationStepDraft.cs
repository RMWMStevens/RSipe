namespace RSipe.Client.Services;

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
