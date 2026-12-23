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
    /// <summary>The people of the pick, the caller first, with the name and the "Remember what I ate" switch of each.</summary>
    public static async Task<CookedPerson[]?> ReadPeopleAsync(RSipeDbContext database, int me, EatingPick? pick, CancellationToken cancellationToken)
    {
        var rows = await RowsAsync(database, me, pick, cancellationToken);
        return rows is null ? null : [.. rows.Select(row => new CookedPerson(row.Id, row.Name, row.Keeps))];
    }

    /// <summary>The ids of the people of the pick, the caller included.</summary>
    public static async Task<int[]?> ReadIdsAsync(RSipeDbContext database, int me, EatingPick? pick, CancellationToken cancellationToken)
    {
        var rows = await RowsAsync(database, me, pick, cancellationToken);
        return rows?.Select(row => row.Id).ToArray();
    }

    private sealed record Row(int Id, string Name, bool Keeps);

    private static async Task<Row[]?> RowsAsync(RSipeDbContext database, int me, EatingPick? pick, CancellationToken cancellationToken)
    {
        var mine = await database.Users.AsNoTracking()
            .Where(user => user.Id == me)
            .Select(user => new Row(user.Id, user.DisplayName, user.RememberWhatIAte))
            .FirstOrDefaultAsync(cancellationToken);
        if (mine is null)
            return null;

        int[] others;
        if (pick is null)
        {
            // No pick: the default group, when the caller accepted it; else only the caller.
            var group = await database.Users.AsNoTracking()
                .Where(user => user.Id == me && user.DefaultGroupId != null
                    && database.GroupMembers.Any(member => member.GroupId == user.DefaultGroupId && member.UserId == me && member.AcceptedAt != null))
                .Select(user => user.DefaultGroupId)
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

        var rows = await database.Users.AsNoTracking()
            .Where(user => others.Contains(user.Id))
            .Select(user => new Row(user.Id, user.DisplayName, user.RememberWhatIAte))
            .ToListAsync(cancellationToken);
        return [mine, .. rows.OrderByName(row => row.Name, row => row.Id)];
    }

    // The accepted members of a group, without the caller.
    private static Task<int[]> AcceptedMembersAsync(RSipeDbContext database, int groupId, int me, CancellationToken cancellationToken) =>
        database.GroupMembers.AsNoTracking()
            .Where(member => member.GroupId == groupId && member.UserId != me && member.AcceptedAt != null)
            .Select(member => member.UserId)
            .ToArrayAsync(cancellationToken);
}
