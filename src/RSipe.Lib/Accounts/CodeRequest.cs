namespace RSipe.Lib.Accounts;

/// <summary>
/// Asks for a sign-in code. <see cref="Language"/> is the app's language, for the mail.
/// <see cref="FailedRequestId"/> is the id of an earlier request whose mail failed: it skips the wait
/// for a new code of that address.
/// </summary>
public sealed record CodeRequest(string Email, MailLanguage Language, string? FailedRequestId = null);
