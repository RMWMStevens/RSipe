namespace RSipe.Lib.Recipes;

/// <summary>
/// The answer of <c>PUT /api/v1/recipes/{id}/cooked</c>: the ids of the rows this save added, so Undo can remove
/// exactly that.
/// </summary>
/// <param name="Added">The ids of the rows this save added; a row that was already there is not in it.</param>
public sealed record CookedSaved(IReadOnlyList<int> Added);
