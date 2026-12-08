namespace RSipe.Lib.Accounts;

/// <summary>An open invite on the People page. The times are in UTC.</summary>
public sealed record InviteSummary(int Id, string Name, string Email, MailLanguage Language, DateTime CreatedAt, DateTime? LastSentAt);
