namespace RSipe.Lib.Recipes;

/// <summary>
/// A variation that a member other than the recipe's author added. It is credited to its creator; its creator and
/// the admin manage it. The reader picks it by <see cref="Number"/>, a negative number made from its id, so the
/// author's variations keep 1, 2, … and a pick stays on the same variation when the author adds or removes one.
/// </summary>
/// <param name="CreatorName">Null for a creator who left: the app shows "former member".</param>
/// <param name="IsMine">True for the caller's own variation.</param>
/// <param name="CanManage">True for its creator and for the admin: they edit and remove it.</param>
/// <param name="NeedsUpdate">
/// True when a line or a step it points at is gone or different (<see cref="ContributedFit"/>). Only its creator and
/// the admin get such a variation, with <paramref name="Problems"/> naming what does not fit.
/// </param>
public sealed record ContributedVariation(
    int Id,
    string? CreatorName,
    bool IsMine,
    bool CanManage,
    bool NeedsUpdate,
    RecipeVariation Variation,
    IReadOnlyList<ContributedProblem> Problems)
{
    /// <summary>
    /// Returns the variation without the changes and steps named in <see cref="Problems"/>: each of them would stand on
    /// whatever line or step holds its old position. What readers apply, and what the editor starts from.
    /// </summary>
    public RecipeVariation Fitting() =>
        Problems.Count == 0
            ? Variation
            : Variation with
            {
                Changes = [.. Variation.Changes.Where((_, index) => Problems.All(problem => problem.Change != index))],
                Steps = [.. Variation.Steps.Where((_, index) => Problems.All(problem => problem.Step != index))],
            };

    /// <summary>The number that picks this variation: <c>-Id</c>.</summary>
    public int Number => NumberOf(Id);

    /// <summary>The number that picks the contributed variation with this id.</summary>
    public static int NumberOf(int id) => -id;
}
