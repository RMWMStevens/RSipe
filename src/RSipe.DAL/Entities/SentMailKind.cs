namespace RSipe.DAL.Entities;

/// <summary>What a sent mail was. Stored as its number, so keep the numbers.</summary>
public enum SentMailKind
{
    SignInCode = 0,
    Invite = 1,
    JoinRequestList = 2,
}
