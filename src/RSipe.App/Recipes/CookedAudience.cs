using Microsoft.EntityFrameworkCore;
using RSipe.App.Groups;
using RSipe.DAL;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Recipes;

/// <summary>
/// Who counts as eating for the cooked marks: the caller, and the people the <c>eating</c> pick names. Unlike the food
/// rule checks (<see cref="GroupRuleSource"/>), this does not filter by food-rule sharing: who ate follows "Who's
/// eating", not whose rules count. Only accepted members count; an invite counts for nothing. A pick the caller may not
/// make answers <see langword="null"/>, as an unknown id, like the rule checks do.
/// </summary>
internal static class CookedAudience
{
    /// <summary>The ids of the people of the pick, the caller first. No names are read: the list call needs only the ids.</summary>
    public static async Task<int[]?> ReadIdsAsync(RSipeDbContext database, int me, EatingPick? pick, CancellationToken cancellationToken)
    {
        int[] others;
        if (pick is null)
        {
            // No pick: the default group, when the caller accepted it; else only the caller. One query, as GroupRuleSource reads it.
            var group = await database.Groups.AsNoTracking()
                .Where(row => database.Users.Any(user => user.Id == me && user.DefaultGroupId == row.Id)
                    && database.GroupMembers.Any(member => member.GroupId == row.Id && member.UserId == me && member.AcceptedAt != null))
                .Select(row => (int?)row.Id)
                .FirstOrDefaultAsync(cancellationToken);
            others = group is null ? [] : await AcceptedMembersAsync(database, group.Value, me, cancellationToken);
        }
        else if (pick.IsOnlyMe)
        {
            others = [];
        }
        else if (pick.GroupId is { } id)
        {
            if (!await database.GroupMembers.AsNoTracking().AnyAsync(member => member.GroupId == id && member.UserId == me && member.AcceptedAt != null, cancellationToken))
                return null;
            others = await AcceptedMembersAsync(database, id, me, cancellationToken);
        }
        else
        {
            // A pick of people: each must share an accepted group with the caller, or the whole pick is an unknown id.
            var groupmates = await GroupmateIds.Of(database, me).ToListAsync(cancellationToken);
            var wanted = pick.People.ToList();
            others = await database.Users.AsNoTracking()
                .Where(user => wanted.Contains(user.Id) && user.Id != me && groupmates.Contains(user.Id))
                .Select(user => user.Id)
                .ToArrayAsync(cancellationToken);
            if (others.Length != wanted.Count)
                return null;
        }

        return [me, .. others];
    }

    /// <summary>The people of the pick, the caller first, with the name and the "Remember what I ate" switch of each.</summary>
    public static async Task<CookedPerson[]?> ReadPeopleAsync(RSipeDbContext database, int me, EatingPick? pick, CancellationToken cancellationToken)
    {
        var ids = await ReadIdsAsync(database, me, pick, cancellationToken);
        if (ids is null)
            return null;

        var people = await database.Users.AsNoTracking()
            .Where(user => ids.Contains(user.Id))
            .Select(user => new CookedPerson(user.Id, user.DisplayName, user.RememberWhatIAte))
            .ToListAsync(cancellationToken);
        var mine = people.FirstOrDefault(person => person.Id == me);
        if (mine is null)
            return null;
        return [mine, .. people.Where(person => person.Id != me).OrderByName(person => person.Name, person => person.Id)];
    }

    // The accepted members of a group, without the caller.
    private static Task<int[]> AcceptedMembersAsync(RSipeDbContext database, int groupId, int me, CancellationToken cancellationToken) =>
        database.GroupMembers.AsNoTracking()
            .Where(member => member.GroupId == groupId && member.UserId != me && member.AcceptedAt != null)
            .Select(member => member.UserId)
            .ToArrayAsync(cancellationToken);
}
