using RSipe.Lib.Accounts;

namespace RSipe.App.Login;

/// <summary>
/// How a sign-in with a code ended: signed in (with the session token for the cookie), failed (the
/// 400 body), or over the client address's limit (how long to wait).
/// </summary>
public sealed record VerifyOutcome(Me? Me, string? Token, SignInFailure? Failure, TimeSpan? RetryAfter)
{
    public static readonly VerifyOutcome NewCodeNeeded = new(null, null, new SignInFailure(SignInFailureReason.NewCodeNeeded, 0), null);

    public static VerifyOutcome Wrong(int triesLeft) => new(null, null, new SignInFailure(SignInFailureReason.WrongCode, triesLeft), null);

    public static VerifyOutcome SignedIn(Me me, string token) => new(me, token, null, null);

    public static VerifyOutcome Wait(TimeSpan retryAfter) => new(null, null, null, retryAfter);
}
