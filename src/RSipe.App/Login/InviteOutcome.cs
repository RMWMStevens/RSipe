namespace RSipe.App.Login;

/// <summary>How inviting someone, or sending an invite again, ended.</summary>
public enum InviteOutcome
{
    Sent,
    AlreadyMember,
    AlreadyInvited,
    NotFound,

    /// <summary>The day's mails are used up; <see cref="InviteResult.RetryAfter"/> says for how long.</summary>
    MailsUsedUp,

    /// <summary>The mail server refused the mail or could not be reached. The invite stays.</summary>
    MailFailed,
}
