using RSipe.Lib.Recipes;

namespace RSipe.Lib.AtHome;

/// <summary>
/// One row of the At home list: a catalogue ingredient in counted packs (<see cref="Ingredient"/>), or a ready-to-eat
/// item with a typed <see cref="Name"/> and no pack. <see cref="Count"/> is 1 to <see cref="AtHomeRules.CountMax"/>.
/// <see cref="Pack"/> is the size of one pack, filled in from the catalogue where it has one, and empty for an item
/// without an amount and for a ready-to-eat item. <see cref="InFreezer"/> is never true for a ready-to-eat item.
/// </summary>
public sealed record AtHomeItem(
    int Id,
    IngredientName? Ingredient,
    string? Name,
    int Count,
    PackSize? Pack,
    bool InFreezer);
