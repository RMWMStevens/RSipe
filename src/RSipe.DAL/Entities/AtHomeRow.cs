using RSipe.Lib.AtHome;
using RSipe.Lib.Recipes;

namespace RSipe.DAL.Entities;

/// <summary>
/// One row of the At home list: a catalogue ingredient in counted packs
/// (<see cref="IngredientId"/>), or a ready-to-eat item with a typed <see cref="Name"/> and no pack.
/// It belongs to a group's list (<see cref="GroupId"/>) or to a member's own list (<see cref="OwnerId"/>):
/// exactly one of the two is set. The database deletes the row with its group. It refuses to delete an
/// ingredient that has rows, so the admin's remove moves them first. A member's row stays when they leave,
/// so leaving deletes their own list by hand. See docs/features/at-home.md.
/// </summary>
public sealed class AtHomeRow
{
    public int Id { get; set; }

    public int? GroupId { get; set; }

    public int? OwnerId { get; set; }

    /// <summary>The catalogue ingredient. Empty for a ready-to-eat item, which has a <see cref="Name"/> instead.</summary>
    public int? IngredientId { get; set; }

    /// <summary>The typed name of a ready-to-eat item, at most <see cref="AtHomeRules.NameMax"/> characters. Empty for a catalogue ingredient.</summary>
    public string? Name { get; set; }

    /// <summary>The packs held, 1 to <see cref="AtHomeRules.CountMax"/>.</summary>
    public int Count { get; set; }

    /// <summary>
    /// The content of one pack, in <see cref="PackUnit"/>: <see cref="Unit.Gram"/>, <see cref="Unit.Millilitre"/>
    /// or <see cref="Unit.Piece"/>. Empty for an item without an amount and for a ready-to-eat item; set together
    /// with <see cref="PackUnit"/>.
    /// </summary>
    public int? PackAmount { get; set; }

    /// <summary>The unit of <see cref="PackAmount"/>. Empty when <see cref="PackAmount"/> is.</summary>
    public Unit? PackUnit { get; set; }

    /// <summary>Whether the packs are in the freezer. Always false for a ready-to-eat item.</summary>
    public bool InFreezer { get; set; }

    public DateTime CreatedAt { get; set; }
}
