namespace RSipe.DAL.Entities;

/// <summary>
/// A sign-in code. Every request for a code adds one, also for an address that is no member, so a
/// sign-in answers the same for every address; only the address of a member, an open invite or the admin gets
/// the mail. Only the newest code of an address works.
/// </summary>
public sealed class SignInCode
{
    public int Id { get; set; }

    /// <summary>SHA-256 of the normalized address, in hex: the address itself is not stored.</summary>
    public string EmailHash { get; set; } = "";

    /// <summary>SHA-256 of <see cref="EmailHash"/> and the code, in hex.</summary>
    public string CodeHash { get; set; } = "";

    public DateTime CreatedAt { get; set; }

    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// Sign-in calls that compared a code against this one, the right one included. Each call counts
    /// its try before the compare, so calls at the same time can't try more than the limit.
    /// </summary>
    public int Tries { get; set; }

    /// <summary>When the code signed someone in; it works only once.</summary>
    public DateTime? UsedAt { get; set; }
}
