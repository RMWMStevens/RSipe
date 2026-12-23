using RSipe.Lib.Accounts;

namespace RSipe.DAL.Entities;

/// <summary>
/// Someone's request to join, waiting for the admin. Approving it makes an <see cref="Invite"/> and deletes the row, and
/// declining deletes it; one without an answer goes after 30 days. So no name or address of someone who never joined stays.
/// See docs/features/join-requests.md.
/// </summary>
public sealed class JoinRequest
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    /// <summary>As <see cref="EmailAddress.Normalize"/> writes it. One waiting request per address.</summary>
    public string Email { get; set; } = "";

    /// <summary>The optional message; empty when there is none.</summary>
    public string Note { get; set; } = "";

    /// <summary>The name the visitor typed in the check question, as typed; null for a request from before it existed.</summary>
    public string? Knows { get; set; }

    /// <summary>The language of the page the request came from: the invite goes out in it.</summary>
    public MailLanguage Language { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>When a push service took a notification about it, or a list mail named it; empty until then.</summary>
    public DateTime? ToldAt { get; set; }
}
