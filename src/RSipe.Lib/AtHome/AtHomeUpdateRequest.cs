using RSipe.Lib.Recipes;

namespace RSipe.Lib.AtHome;

/// <summary>
/// The body of a change to an At home item: its pack size and freezer tick. A ready-to-eat item has neither,
/// so the server refuses the change for one. The list it belongs to is the route's <c>groupId</c> query.
/// </summary>
public sealed record AtHomeUpdateRequest(
    int? PackAmount,
    Unit? PackUnit,
    bool InFreezer);
