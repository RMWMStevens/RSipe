namespace RSipe.Lib.AtHome;

/// <summary>
/// The answer of <c>GET /api/v1/at-home/cooked?recipe=</c>, for the Cooked sheet: the caller's At home list, and the
/// days of the sheet on which someone who shares that list already has the recipe marked as cooked.
/// </summary>
/// <param name="Items">The list's items: the default group's, or the caller's own without one.</param>
/// <param name="Marked">The marked days; on one of them the sheet takes nothing off unless the member changes it.</param>
public sealed record CookedAtHome(AtHomeItem[] Items, DateOnly[] Marked);
