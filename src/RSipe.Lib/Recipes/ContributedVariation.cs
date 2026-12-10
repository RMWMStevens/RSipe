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
    /// <summary>The number that picks this variation: <c>-Id</c>.</summary>
    public int Number => NumberOf(Id);

    /// <summary>The number that picks the contributed variation with this id.</summary>
    public static int NumberOf(int id) => -id;
}

/// <summary>
/// One thing a contributed variation points at that the recipe does not have: a change (<see cref="Change"/>, its
/// place in the variation's changes) with the base line it was made for (<see cref="WasLine"/>), or a step
/// (<see cref="Step"/>) with the text of the base step it was made for (<see cref="WasStep"/>).
/// </summary>
public sealed record ContributedProblem(int? Change, int? Step, RecipeIngredientLine? WasLine, string? WasStep);
