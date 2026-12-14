namespace RSipe.Lib.Groups;

/// <summary>A member of a group, or a member who can be added to one: the id and the display name, never the email address.</summary>
public sealed record GroupMemberName(int Id, string Name);
