using RSipe.DAL;

namespace RSipe.App.Groups;

/// <summary>Who shares a group with a member, for the recipe lists, the shared notes, the ratings and the cooked marks.</summary>
internal static class GroupmateIds
{
    /// <summary>
    /// The members who share a group with <paramref name="me"/>, not <paramref name="me"/>. Both have accepted the group:
    /// an invite counts for nothing.
    /// </summary>
    public static IQueryable<int> Of(RSipeDbContext database, int me) =>
        database.GroupMembers
            .Where(other => other.UserId != me && other.AcceptedAt != null
                && database.GroupMembers.Any(mine => mine.UserId == me && mine.GroupId == other.GroupId && mine.AcceptedAt != null))
            .Select(other => other.UserId);
}
