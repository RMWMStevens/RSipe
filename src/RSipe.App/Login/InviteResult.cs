using RSipe.Lib.Accounts;

namespace RSipe.App.Login;

/// <summary>The outcome of an invite, with the invite when it went out, or how long to wait.</summary>
public sealed record InviteResult(InviteOutcome Outcome, InviteSummary? Invite, TimeSpan? RetryAfter)
{
    public static InviteResult Of(InviteOutcome outcome) => new(outcome, null, null);

    public static InviteResult Wait(TimeSpan retryAfter) => new(InviteOutcome.MailsUsedUp, null, retryAfter);
}
