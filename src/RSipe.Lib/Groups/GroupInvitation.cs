namespace RSipe.Lib.Groups;

/// <summary>
/// A group the caller is invited to and has not accepted: its id and name, and the names of the people who accepted it.
/// Nothing else of the group is shown before the caller accepts.
/// </summary>
public sealed record GroupInvitation(int GroupId, string Name, string[] AcceptedNames);
