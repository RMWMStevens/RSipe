namespace RSipe.Lib.Recipes;

/// <summary>
/// The answer of <c>PUT /api/v1/recipes/{id}/cooked</c>: what the save added, so Undo can remove exactly that.
/// </summary>
/// <param name="Added">The ids of the rows this save added; a row that was already there is not in it.</param>
/// <param name="Marked">How many people the save marked, the people of the request.</param>
public sealed record CookedSaved(IReadOnlyList<int> Added, int Marked);
