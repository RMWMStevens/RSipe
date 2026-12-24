namespace RSipe.Lib.AtHome;

/// <summary>
/// The At home list as the API sends it. The list is a group's (<see cref="GroupId"/> and <see cref="GroupName"/>)
/// or the member's own, when both are empty. <see cref="Items"/> holds the ingredient rows and the ready-to-eat
/// items together; the page shows the ready-to-eat items under their own heading.
/// </summary>
public sealed record AtHomeList(
    int? GroupId,
    string? GroupName,
    AtHomeItem[] Items);
