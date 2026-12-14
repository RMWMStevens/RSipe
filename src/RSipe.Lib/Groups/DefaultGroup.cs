namespace RSipe.Lib.Groups;

/// <summary>
/// The group a member checks recipes against next to their own food rules, as <c>GET</c> and <c>PUT /api/v1/groups/default</c>
/// give and take it. <see langword="null"/> is "only my rules".
/// </summary>
public sealed record DefaultGroup(int? GroupId);
