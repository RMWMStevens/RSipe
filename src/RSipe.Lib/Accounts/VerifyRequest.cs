namespace RSipe.Lib.Accounts;

/// <summary>Signs in with the code from the mail.</summary>
public sealed record VerifyRequest(string Email, string Code, MailLanguage Language);
