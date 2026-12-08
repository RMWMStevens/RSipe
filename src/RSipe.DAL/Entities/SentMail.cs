namespace RSipe.DAL.Entities;

/// <summary>
/// One mail RSipe sent, without its address, for the limit of mails a day. In the database, so a
/// restart does not reset the count.
/// </summary>
public sealed class SentMail
{
    public int Id { get; set; }

    public SentMailKind Kind { get; set; }

    public DateTime SentAt { get; set; }
}

/// <summary>Stored as its number, so keep the numbers.</summary>
public enum SentMailKind
{
    SignInCode = 0,
    Invite = 1,
}
