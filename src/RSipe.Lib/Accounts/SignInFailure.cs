namespace RSipe.Lib.Accounts;

/// <summary>The body of a 400 answer to a sign-in.</summary>
public sealed record SignInFailure(SignInFailureReason Reason, int TriesLeft);
