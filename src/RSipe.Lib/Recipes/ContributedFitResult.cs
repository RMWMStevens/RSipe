namespace RSipe.Lib.Recipes;

/// <summary>
/// Where each pointer of a contributed variation goes in the recipe as it is now (<c>FromLines</c>,
/// <c>ReplacesSteps</c>, <c>AfterSteps</c>, one entry per change and per step), and which changes and steps
/// have no place (<c>BadChanges</c>, <c>BadSteps</c>, as positions in the variation). A pointer without a place keeps its
/// position.
/// </summary>
public sealed record ContributedFitResult(
    IReadOnlyList<int?> FromLines,
    IReadOnlyList<int?> ReplacesSteps,
    IReadOnlyList<int?> AfterSteps,
    IReadOnlyList<int> BadChanges,
    IReadOnlyList<int> BadSteps)
{
    public bool Fits => BadChanges.Count == 0 && BadSteps.Count == 0;
}
