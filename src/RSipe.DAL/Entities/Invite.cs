using RSipe.Lib.Accounts;

namespace RSipe.DAL.Entities;

/// <summary>
/// An admin's invite. It works until someone signs in with its address (<see cref="UserId"/>), and at most 30 days
/// after its last mail (<c>InviteRules</c> in the app).
/// Withdrawing an invite deletes its row, so the name and address of someone who never joined go too.
/// </summary>
public sealed class Invite
{
    public int Id { get; set; }

    /// <summary>The name the new member gets.</summary>
    public string Name { get; set; } = "";

    /// <summary>As <see cref="EmailAddress.Normalize"/> writes it.</summary>
    public string Email { get; set; } = "";

    public MailLanguage Language { get; set; }

    public int InvitedById { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>When the last invite mail went out; empty when none did. The 30 days count from it, else from <see cref="CreatedAt"/>.</summary>
    public DateTime? LastSentAt { get; set; }

    /// <summary>The member the invite became.</summary>
    public int? UserId { get; set; }
}
