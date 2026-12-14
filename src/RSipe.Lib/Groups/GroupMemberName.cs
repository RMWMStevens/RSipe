namespace RSipe.Lib.Groups;

/// <summary>
/// A member of a group, or a member the group can invite: the id and the display name, never the email address.
/// <paramref name="Accepted"/> is false for a person who is invited and has not accepted yet.
/// </summary>
public sealed record GroupMemberName(int Id, string Name, bool Accepted = true);
