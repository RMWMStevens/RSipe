using RSipe.DAL.Entities;

namespace RSipe.App.Login;

/// <summary>How long an invite works.</summary>
public static class InviteRules
{
    /// <summary>From its last mail, or from its creation when no mail went out. "Send again" starts it anew.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    public static bool IsExpired(Invite invite, DateTime now) => (invite.LastSentAt ?? invite.CreatedAt) <= now - Lifetime;
}
