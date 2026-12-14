namespace RSipe.Lib.Groups;

/// <summary>A group the caller is in, with its members by name, sorted by name.</summary>
public sealed record GroupSummary(int Id, string Name, GroupMemberName[] Members);
