namespace RSipe.Lib.AtHome;

/// <summary>
/// The days an item of the At home list is planned on, earliest first, from today to <see cref="AtHomeRules.PlannedDays"/>
/// days in all, in the week plan of the list's group, or in "Only me" for the member's own list.
/// </summary>
public sealed record AtHomePlanned(int ItemId, DateOnly[] Days);
