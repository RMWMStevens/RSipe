using RSipe.Lib.Week;

namespace RSipe.DAL.Entities;

/// <summary>
/// A ready-to-eat item or a note on a day of a week plan. The plan is a group's (<see cref="GroupId"/>) or a member's own
/// (<see cref="OwnerId"/>): exactly one of the two. The database deletes the row with the group of the plan. A member's row
/// stays when they leave, so leaving deletes their own plan's rows by hand. See docs/features/day-entries.md.
/// </summary>
public sealed class DayEntryRow
{
    public int Id { get; set; }

    public int? GroupId { get; set; }

    public int? OwnerId { get; set; }

    public DateOnly Day { get; set; }

    /// <summary>The note, or the ready-to-eat item's name, at most <see cref="DayEntryRules.TextMax"/> characters.</summary>
    public string Text { get; set; } = "";

    /// <summary>How many of a ready-to-eat item. Empty for a note.</summary>
    public int? Count { get; set; }

    /// <summary>The group whose At home list the item came from. Empty for a note, a member's own list, and once that group is gone.</summary>
    public int? ListGroupId { get; set; }

    /// <summary>The member whose own At home list the item came from. Empty for a note, a group's list, and once that member left.</summary>
    public int? ListOwnerId { get; set; }

    /// <summary>What "Eaten" took off that list, 0 when nothing was left there. Empty when not eaten.</summary>
    public int? Taken { get; set; }

    public DateTime CreatedAt { get; set; }
}
