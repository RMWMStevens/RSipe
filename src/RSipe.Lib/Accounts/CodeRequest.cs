namespace RSipe.Lib.Accounts;

/// <summary>Asks for a sign-in code. <see cref="Language"/> is the app's language, for the mail.</summary>
public sealed record CodeRequest(string Email, MailLanguage Language);
