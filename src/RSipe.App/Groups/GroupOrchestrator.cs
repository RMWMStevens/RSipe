using Microsoft.EntityFrameworkCore;
using RSipe.App.Hosting;
using RSipe.App.Push;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Groups;
using RSipe.Lib.Text;

namespace RSipe.App.Groups;

/// <summary>
/// The group actions behind the API. A group is read and changed only by the members who accepted it: anyone else,
/// an invited person included, gets <see cref="GroupOutcome.NotFound"/>, as for someone else's draft. Any such member
/// may rename the group, invite and remove people and delete it; a group with no accepted member left is deleted.
/// An invited person sees only the invitation (<see cref="InvitationsAsync"/>) and may accept or decline it. A new
/// invitation is queued for a notice to the invited person's devices (<see cref="InviteNoticeQueue"/>).
/// See docs/features/groups.md.
/// </summary>
public sealed class GroupOrchestrator(
    RSipeDbContext database, TimeProvider clock, InviteNoticeQueue notices, RequestLimits limits, ILogger<GroupOrchestrator> logger)
{
    /// <summary>The caller's groups by name, each with its members by name. An invite is not a group yet.</summary>
    public async Task<GroupSummary[]> ListAsync(int me, CancellationToken cancellationToken)
    {
        var groups = await database.Groups.AsNoTracking()
            .Where(group => database.GroupMembers.Any(row => row.GroupId == group.Id && row.UserId == me && row.AcceptedAt != null))
            .Select(group => new { group.Id, group.Name })
            .ToArrayAsync(cancellationToken);
        var members = await MembersOfAsync(groups.Select(group => group.Id).ToArray(), cancellationToken);
        return [.. groups
            .Select(group => new GroupSummary(group.Id, group.Name, members[group.Id].ToArray()))
            .OrderByName(group => group.Name, group => group.Id)];
    }

    /// <summary>Every active member's id and display name, for the picker that adds people to a group. Never an email address.</summary>
    public async Task<GroupMemberName[]> MemberNamesAsync(CancellationToken cancellationToken)
    {
        var names = await database.Users.AsNoTracking()
            .Where(user => user.LeftAt == null && user.DisplayName != "")
            .Select(user => new GroupMemberName(user.Id, user.DisplayName))
            .ToArrayAsync(cancellationToken);
        return Sorted(names);
    }

    public async Task<GroupResult> GetAsync(int id, int me, CancellationToken cancellationToken) =>
        await SummaryAsync(id, me, cancellationToken) is { } group ? new GroupResult(GroupOutcome.Ok, group) : GroupResult.NotFound;

    /// <summary>
    /// The groups the caller is invited to and has not accepted, by name. Each shows the names of the people who accepted
    /// it and nothing else of the group.
    /// </summary>
    public async Task<GroupInvitation[]> InvitationsAsync(int me, CancellationToken cancellationToken)
    {
        var invites = await database.GroupMembers.AsNoTracking()
            .Where(row => row.UserId == me && row.AcceptedAt == null)
            .Join(database.Groups, row => row.GroupId, group => group.Id, (row, group) => new { group.Id, group.Name })
            .ToArrayAsync(cancellationToken);
        var ids = invites.Select(invite => invite.Id).ToArray();
        var accepted = await database.GroupMembers.AsNoTracking()
            .Where(row => ids.Contains(row.GroupId) && row.AcceptedAt != null)
            .Join(database.Users, row => row.UserId, user => user.Id, (row, user) => new { row.GroupId, Member = new GroupMemberName(user.Id, user.DisplayName) })
            .ToArrayAsync(cancellationToken);
        return [.. invites
            .Select(invite => new GroupInvitation(
                invite.Id,
                invite.Name,
                [.. Sorted([.. accepted.Where(row => row.GroupId == invite.Id).Select(row => row.Member)]).Select(member => member.Name)]))
            .OrderByName(invite => invite.Name, invite => invite.GroupId)];
    }

    /// <summary>
    /// Accepts the caller's invite: they become a full member. A caller with no default group checks against this one
    /// from now on, as after creating a group. A caller who is already in the group stays as they are; one who is not
    /// invited gets <see cref="GroupOutcome.NotFound"/>.
    /// </summary>
    public async Task<GroupResult> AcceptAsync(int id, int me, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var accepted = await database.GroupMembers.Where(row => row.GroupId == id && row.UserId == me && row.AcceptedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.AcceptedAt, (DateTime?)now), cancellationToken);
        if (accepted == 0)
            return await IsMemberAsync(id, me, cancellationToken) ? await GetAsync(id, me, cancellationToken) : GroupResult.NotFound;

        await database.Users.Where(user => user.Id == me && user.DefaultGroupId == null)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.DefaultGroupId, (int?)id), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Group {GroupId}: user {UserId} accepted the invite", id, me);
        return await GetAsync(id, me, cancellationToken);
    }

    /// <summary>Creates a group with the caller as its only member, who has accepted it.</summary>
    public async Task<GroupResult> CreateAsync(int me, GroupRequest request, CancellationToken cancellationToken)
    {
        if (GroupRules.CheckName(request.Name) is { } broken)
            return GroupResult.Broken(broken);
        if (limits.TryCountDay("group", me, DailyLimits.NewGroups) is { } wait)
            return GroupResult.Limited(wait);

        var now = clock.GetUtcNow().UtcDateTime;
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var group = new Group { Name = GroupRules.Clean(request.Name), CreatedAt = now };
        database.Groups.Add(group);
        await database.SaveChangesAsync(cancellationToken);
        database.GroupMembers.Add(new GroupMember { GroupId = group.Id, UserId = me, AddedAt = now, AcceptedAt = now });
        await database.SaveChangesAsync(cancellationToken);
        // The first group a member creates becomes the one their checks use; a member who has one keeps it.
        await database.Users.Where(user => user.Id == me && user.DefaultGroupId == null)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.DefaultGroupId, (int?)group.Id), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Group {GroupId} created by user {UserId}", group.Id, me);
        return new GroupResult(GroupOutcome.Created, await SummaryAsync(group.Id, me, cancellationToken));
    }

    public async Task<GroupResult> RenameAsync(int id, int me, GroupRequest request, CancellationToken cancellationToken)
    {
        if (!await IsMemberAsync(id, me, cancellationToken))
            return GroupResult.NotFound;
        if (GroupRules.CheckName(request.Name) is { } broken)
            return GroupResult.Broken(broken);

        var name = GroupRules.Clean(request.Name);
        await database.Groups.Where(group => group.Id == id).ExecuteUpdateAsync(set => set.SetProperty(group => group.Name, name), cancellationToken);
        logger.LogInformation("Group {GroupId} renamed by user {UserId}", id, me);
        return await GetAsync(id, me, cancellationToken);
    }

    /// <summary>
    /// Invites a person to the group: they are invited until they accept, and count for nothing before. A person who is in
    /// it already, or invited already, stays as they are; a person who does not exist, or left the app, is
    /// <see cref="GroupOutcome.Invalid"/>.
    /// </summary>
    public async Task<GroupResult> AddMemberAsync(int id, int me, int userId, CancellationToken cancellationToken)
    {
        if (!await IsMemberAsync(id, me, cancellationToken))
            return GroupResult.NotFound;
        if (!await database.Users.AnyAsync(user => user.Id == userId && user.LeftAt == null, cancellationToken))
            return GroupResult.Invalid("member");

        if (!await database.GroupMembers.AnyAsync(row => row.GroupId == id && row.UserId == userId, cancellationToken))
        {
            // Only a new invitation counts; inviting a person who is invited already does not.
            if (limits.TryCountDay("invitation", me, DailyLimits.Invitations) is { } wait)
                return GroupResult.Limited(wait);

            var invite = database.GroupMembers.Add(new GroupMember { GroupId = id, UserId = userId, AddedAt = clock.GetUtcNow().UtcDateTime });
            // Two invites of the same person at the same moment: the unique index lets one row in, and that row is the invite.
            await database.SaveIgnoringConstraintAsync(cancellationToken);
            if (invite.State == EntityState.Unchanged)
            {
                logger.LogInformation("Group {GroupId}: user {UserId} invited a member", id, me);
                // The notice goes out on its own, so this answer does not wait for the push services.
                notices.Add(userId, id);
            }
        }

        return await GetAsync(id, me, cancellationToken);
    }

    /// <summary>
    /// Takes a member out of the group, the caller included (that is leaving), or takes an invite back. A person who is
    /// not in the group gives the same answer. An invited caller may remove only their own row (that is declining). The
    /// last member to go takes the group, and its invites, with them.
    /// </summary>
    public async Task<GroupOutcome> RemoveMemberAsync(int id, int me, int userId, CancellationToken cancellationToken)
    {
        // An invited caller may only take out their own row: that is declining.
        var allowed = await IsMemberAsync(id, me, cancellationToken)
            || (userId == me && await database.GroupMembers.AnyAsync(row => row.GroupId == id && row.UserId == me, cancellationToken));
        if (!allowed)
            return GroupOutcome.NotFound;

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await database.GroupMembers.Where(row => row.GroupId == id && row.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        // A member who is out of the group does not check against it.
        await database.Users.Where(user => user.Id == userId && user.DefaultGroupId == id)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.DefaultGroupId, (int?)null), cancellationToken);
        await DeleteEmptyGroupsAsync(database, [id], cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Group {GroupId}: user {UserId} took a member out", id, me);
        return GroupOutcome.Ok;
    }

    /// <summary>
    /// The group the caller checks recipes against next to their own rules: <see langword="null"/> for "only my rules",
    /// also when the saved group is not one of theirs.
    /// </summary>
    public async Task<DefaultGroup> GetDefaultAsync(int me, CancellationToken cancellationToken)
    {
        var id = await database.Users.AsNoTracking().Where(user => user.Id == me).Select(user => user.DefaultGroupId).FirstOrDefaultAsync(cancellationToken);
        return new DefaultGroup(id is { } group && await IsMemberAsync(group, me, cancellationToken) ? group : null);
    }

    /// <summary>
    /// Saves the caller's default group, or "only my rules" for <see langword="null"/>. A group the caller is not
    /// in is <see cref="GroupOutcome.NotFound"/>, as for every group call.
    /// </summary>
    public async Task<GroupOutcome> SetDefaultAsync(int me, int? groupId, CancellationToken cancellationToken)
    {
        if (groupId is { } id && !await IsMemberAsync(id, me, cancellationToken))
            return GroupOutcome.NotFound;

        await database.Users.Where(user => user.Id == me).ExecuteUpdateAsync(set => set.SetProperty(user => user.DefaultGroupId, groupId), cancellationToken);
        logger.LogInformation("User {UserId} changed the default group", me);
        return GroupOutcome.Ok;
    }

    /// <summary>Deletes the group with its members.</summary>
    public async Task<GroupOutcome> DeleteAsync(int id, int me, CancellationToken cancellationToken)
    {
        if (!await IsMemberAsync(id, me, cancellationToken))
            return GroupOutcome.NotFound;

        // The database deletes the group's member rows and food rules with it; the members' default group is cleared by hand.
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await database.Users.Where(user => user.DefaultGroupId == id).ExecuteUpdateAsync(set => set.SetProperty(user => user.DefaultGroupId, (int?)null), cancellationToken);
        await database.Groups.Where(group => group.Id == id).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Group {GroupId} deleted by user {UserId}", id, me);
        return GroupOutcome.Ok;
    }

    /// <summary>
    /// Takes a member who leaves the app out of every group, and deletes the groups that are empty then.
    /// The member's own row stays, so the database's cascade does not do it.
    /// </summary>
    internal static async Task RemoveMemberFromAllAsync(RSipeDbContext database, int userId, CancellationToken cancellationToken)
    {
        var groups = await database.GroupMembers.Where(row => row.UserId == userId).Select(row => row.GroupId).ToArrayAsync(cancellationToken);
        await database.GroupMembers.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await DeleteEmptyGroupsAsync(database, groups, cancellationToken);
    }

    // Of the given groups, the ones with no accepted member are empty: they go with their invites. Only these groups are looked at.
    private static Task<int> DeleteEmptyGroupsAsync(RSipeDbContext database, int[] groupIds, CancellationToken cancellationToken) =>
        database.Groups
            .Where(group => groupIds.Contains(group.Id) && !database.GroupMembers.Any(row => row.GroupId == group.Id && row.AcceptedAt != null))
            .ExecuteDeleteAsync(cancellationToken);

    // True for a member who accepted the group; an invited person is not a member yet.
    private Task<bool> IsMemberAsync(int id, int userId, CancellationToken cancellationToken) =>
        IsMemberAsync(database, id, userId, cancellationToken);

    internal static Task<bool> IsMemberAsync(RSipeDbContext database, int id, int userId, CancellationToken cancellationToken) =>
        database.GroupMembers.AnyAsync(row => row.GroupId == id && row.UserId == userId && row.AcceptedAt != null, cancellationToken);

    private async Task<GroupSummary?> SummaryAsync(int id, int me, CancellationToken cancellationToken)
    {
        var group = await database.Groups.AsNoTracking()
            .Where(row => row.Id == id && database.GroupMembers.Any(member => member.GroupId == id && member.UserId == me && member.AcceptedAt != null))
            .Select(row => new { row.Id, row.Name })
            .FirstOrDefaultAsync(cancellationToken);
        if (group is null)
            return null;

        var members = await MembersOfAsync([id], cancellationToken);
        return new GroupSummary(group.Id, group.Name, members[id].ToArray());
    }

    // The members of each group, by name. A group without a row here has no member.
    private async Task<ILookup<int, GroupMemberName>> MembersOfAsync(int[] groupIds, CancellationToken cancellationToken)
    {
        var rows = await database.GroupMembers.AsNoTracking()
            .Where(row => groupIds.Contains(row.GroupId))
            .Join(database.Users, row => row.UserId, user => user.Id, (row, user) => new { row.GroupId, Member = new GroupMemberName(user.Id, user.DisplayName, row.AcceptedAt != null) })
            .ToArrayAsync(cancellationToken);
        return rows
            .GroupBy(row => row.GroupId)
            .SelectMany(group => Sorted([.. group.Select(row => row.Member)]).Select(member => (group.Key, member)))
            .ToLookup(pair => pair.Key, pair => pair.member);
    }

    private static GroupMemberName[] Sorted(GroupMemberName[] names) =>
        [.. names.OrderByName(name => name.Name, name => name.Id)];
}
