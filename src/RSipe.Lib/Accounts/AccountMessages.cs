namespace RSipe.Lib.Accounts;

/// <summary>Asks for a sign-in code. <see cref="Language"/> is the app's language, for the mail.</summary>
public sealed record CodeRequest(string Email, MailLanguage Language);

/// <summary>Signs in with the code from the mail.</summary>
public sealed record VerifyRequest(string Email, string Code, MailLanguage Language);

/// <summary>Why a sign-in with a code failed.</summary>
public enum SignInFailureReason
{
    /// <summary>The code is not right; <see cref="SignInFailure.TriesLeft"/> says how many tries are left.</summary>
    WrongCode,

    /// <summary>No code works for the address any more: used, expired, or tried too often.</summary>
    NewCodeNeeded,
}

/// <summary>The body of a 400 answer to a sign-in.</summary>
public sealed record SignInFailure(SignInFailureReason Reason, int TriesLeft);

/// <summary>Who is signed in.</summary>
public sealed record Me(int Id, string Name, string? Email, UserRole Role);

/// <summary>A member on the People page. <see cref="LastActiveAt"/> is in UTC.</summary>
public sealed record PersonSummary(int Id, string Name, string? Email, UserRole Role, DateTime? LastActiveAt);

/// <summary>An open invite on the People page. The times are in UTC.</summary>
public sealed record InviteSummary(int Id, string Name, string Email, MailLanguage Language, DateTime CreatedAt, DateTime? LastSentAt);

/// <summary>The People page: the members, and the invites nobody signed in with yet.</summary>
public sealed record PeopleList(PersonSummary[] Members, InviteSummary[] Invites);

/// <summary>Invites someone. <see cref="Language"/> is the language of the invite mail.</summary>
public sealed record InviteRequest(string Name, string Email, MailLanguage Language);
