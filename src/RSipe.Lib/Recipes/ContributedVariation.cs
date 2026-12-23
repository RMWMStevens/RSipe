using System.Text.Json.Serialization;

namespace RSipe.Lib.Recipes;

/// <summary>
/// A variation that a member other than the recipe's author added. It is credited to its creator; its creator and
/// the admin manage it. The reader picks it by <see cref="Number"/>, a negative number made from its id, so the
/// author's variations keep 1, 2, … and a pick stays on the same variation when the author adds or removes one.
/// </summary>
/// <param name="CreatorName">Null for a creator who left: the app shows "former member".</param>
/// <param name="IsMine">True for the caller's own variation.</param>
/// <param name="Language">The language its maker wrote it in, <c>nl</c> or <c>en</c>; null for one made before the field existed.</param>
/// <param name="CanManage">True for its creator and for the admin: they edit and remove it.</param>
/// <param name="CanRemove">
/// True for who may remove it: those who manage it, and the recipe's author, who can't edit it. False in a copy stored
/// before the field existed, so ask <c>CanManage || CanRemove</c>.
/// </param>
/// <param name="NeedsUpdate">
/// True after the author's save left a line or step it points at gone or different (<see cref="ContributedFit"/>), an
/// ingredient unnamed, or the recipe's steps plus the steps it adds over <c>RecipeRules.StepsMax</c>. It stays until the variation is saved, also when it fits again. Only its creator, the admin and the recipe's
/// author get such a variation, with <paramref name="Problems"/> naming what does not fit now (empty once it fits).
/// </param>
public sealed record ContributedVariation(
    int Id,
    string? CreatorName,
    bool IsMine,
    bool CanManage,
    bool NeedsUpdate,
    RecipeVariation Variation,
    IReadOnlyList<ContributedProblem> Problems,
    string? Language = null,
    bool CanRemove = false)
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

    /// <summary>The number that picks this variation: <c>-Id</c>. Not sent: the client works it out from <see cref="Id"/>.</summary>
    [JsonIgnore]
    public int Number => NumberOf(Id);

    /// <summary>The number that picks the contributed variation with this id.</summary>
    public static int NumberOf(int id) => -id;
}
