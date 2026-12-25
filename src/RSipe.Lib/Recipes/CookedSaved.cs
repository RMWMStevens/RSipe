namespace RSipe.Lib.Recipes;

/// <summary>
/// The answer of <c>PUT /api/v1/recipes/{id}/cooked</c>: the ids of the rows this save added, so Undo can remove
/// exactly that.
/// </summary>
/// <param name="Added">The ids of the rows this save added; a row that was already there is not in it.</param>
/// <param name="Taken">Set when the save took something off At home: Undo sends it back to put that on the list again.</param>
public sealed record CookedSaved(IReadOnlyList<int> Added, Guid? Taken = null);
