using RSipe.Lib.Accounts;

namespace RSipe.DAL.Entities;

/// <summary>
/// An admin's invite. It is open until someone signs in with its address (<see cref="UserId"/>) or
/// the admin withdraws it (<see cref="WithdrawnAt"/>).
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

    /// <summary>When the last invite mail went out; empty when none did.</summary>
    public DateTime? LastSentAt { get; set; }

    /// <summary>The member the invite became.</summary>
    public int? UserId { get; set; }

    public DateTime? WithdrawnAt { get; set; }
}
