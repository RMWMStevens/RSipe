namespace RSipe.Lib.Week;

/// <summary>
/// Something on a day of a week plan without a recipe: a ready-to-eat item from At home (<see cref="Count"/> of them), or a
/// typed note (no <see cref="Count"/>). The plan is a group's (<see cref="GroupId"/>) or, when that is empty, the caller's
/// own "Only me" plan. <see cref="Text"/> is the note, or the item's name. <see cref="Eaten"/> is true once the item was taken off At home.
/// </summary>
public sealed record DayEntry(int Id, int? GroupId, DateOnly Day, string Text, int? Count, bool Eaten);

/// <summary>
/// The body of an add to a day: a ready-to-eat item of the caller's At home list (<see cref="ItemId"/> and
/// <see cref="Count"/>), or a note (<see cref="Text"/>, no item).
/// </summary>
public sealed record DayEntryRequest(int? GroupId, DateOnly Day, string? Text, int? ItemId, int? Count);

/// <summary>The body of a change: the day, and the text of a note or the number of a ready-to-eat item.</summary>
public sealed record DayEntryChange(DateOnly Day, string? Text, int? Count);

/// <summary>A ready-to-eat item of the caller's At home list with the number that is not planned yet (<see cref="Left"/>).</summary>
public sealed record ReadyItem(int Id, string Name, int Left);
