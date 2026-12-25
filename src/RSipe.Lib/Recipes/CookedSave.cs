namespace RSipe.Lib.Recipes;

/// <summary>
/// The body of <c>PUT /api/v1/recipes/{id}/cooked</c>: the day the people ate the recipe, and the people who did.
/// The caller is in <see cref="People"/> too, when they ate.
/// </summary>
/// <param name="Day">The day, as the member's device gives it; the last 7 days can be picked.</param>
/// <param name="People">The members who ate, by id. Each must be the caller or share an accepted group with them.</param>
/// <param name="Used">What the save takes off the caller's At home list, saved together with the marks; empty or
/// null takes nothing off.</param>
public sealed record CookedSave(DateOnly Day, IReadOnlyList<int> People, IReadOnlyList<CookedUse>? Used = null);
