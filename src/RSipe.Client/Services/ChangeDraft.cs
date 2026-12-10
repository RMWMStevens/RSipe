using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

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
