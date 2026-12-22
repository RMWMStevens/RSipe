namespace RSipe.Lib.Accounts;

/// <summary>An open invite on the People page. The time is in UTC. An expired one works again after "Send again".</summary>
public sealed record InviteSummary(int Id, string Name, string Email, DateTime CreatedAt, bool Expired);
