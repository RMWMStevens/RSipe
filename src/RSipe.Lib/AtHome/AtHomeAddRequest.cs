using RSipe.Lib.Recipes;

namespace RSipe.Lib.AtHome;

/// <summary>
/// The body of an add to the At home list: a catalogue ingredient (<see cref="IngredientId"/>) with its pack size
/// and freezer tick, or a typed <see cref="Name"/> for a ready-to-eat item, which has no pack and no tick.
/// <see cref="Count"/> is how many packs the add puts on, 1 to <see cref="AtHomeRules.CountMax"/>; an add that
/// matches a row already there raises its count by that many. The list it goes to is the route's <c>groupId</c>
/// query, not this body.
/// </summary>
public sealed record AtHomeAddRequest(
    int? IngredientId,
    string? Name,
    int? PackAmount,
    Unit? PackUnit,
    bool InFreezer,
    int Count = 1);
