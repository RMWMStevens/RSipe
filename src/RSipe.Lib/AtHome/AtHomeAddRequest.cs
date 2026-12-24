using RSipe.Lib.Recipes;

namespace RSipe.Lib.AtHome;

/// <summary>
/// The body of an add to the At home list: a catalogue ingredient (<see cref="IngredientId"/>) with its pack size
/// and freezer tick, or a typed <see cref="Name"/> for a ready-to-eat item, which has no pack and no tick.
/// The list it goes to is the route's <c>groupId</c> query, not this body.
/// </summary>
public sealed record AtHomeAddRequest(
    int? IngredientId,
    string? Name,
    int? PackAmount,
    Unit? PackUnit,
    bool InFreezer);
