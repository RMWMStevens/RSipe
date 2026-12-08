namespace RSipe.Lib.Accounts;

/// <summary>Invites someone. <see cref="Language"/> is the language of the invite mail.</summary>
public sealed record InviteRequest(string Name, string Email, MailLanguage Language);
