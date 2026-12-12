namespace RSipe.Lib.Accounts;

/// <summary>
/// The answer to the question whether a code mail failed. <see cref="Failed"/> is false for a mail
/// that went, for an address that is no member, and for an id the server does not know.
/// </summary>
public sealed record CodeMailAnswer(bool Failed);
