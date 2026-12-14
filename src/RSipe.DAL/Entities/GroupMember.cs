namespace RSipe.DAL.Entities;

/// <summary>
/// A member of a group. One row per group and member. The member's row stays when they leave the app, so
/// leaving deletes their memberships by hand.
/// </summary>
public sealed class GroupMember
{
    public int Id { get; set; }

    public int GroupId { get; set; }

    public int UserId { get; set; }

    public DateTime AddedAt { get; set; }

    /// <summary>When the member accepted the group. Empty means invited: the row counts for nothing until then.</summary>
    public DateTime? AcceptedAt { get; set; }
}
