namespace RSipe.DAL.Entities;

/// <summary>A signed-in device. The token itself is only in the cookie or the app.</summary>
public sealed class Session
{
    public int Id { get; set; }

    public int UserId { get; set; }

    /// <summary>SHA-256 of the token, in hex.</summary>
    public string TokenHash { get; set; } = "";

    public DateTime CreatedAt { get; set; }

    /// <summary>Written at most once a day; the session ends 180 days after it, or a year after <see cref="CreatedAt"/>.</summary>
    public DateTime LastUsedAt { get; set; }
}
