using Microsoft.EntityFrameworkCore;
using RSipe.App.Food;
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
    /// <summary>The people of the pick, the caller first, with the name and the "Remember what I ate" switch of each.
    /// Who is in the pick comes from <see cref="GroupRuleSource"/>, as for the recipe list.</summary>
    public static async Task<CookedPerson[]?> ReadPeopleAsync(RSipeDbContext database, int me, EatingPick? pick, CancellationToken cancellationToken)
    {
        if (await GroupRuleSource.ReadAsync(database, me, pick, cancellationToken) is not { } eating)
            return null;
        int[] ids = eating.Group is { } others ? [me, .. others.AcceptedIds] : [me];

        var people = await database.Users.AsNoTracking()
            .Where(user => ids.Contains(user.Id))
            .Select(user => new CookedPerson(user.Id, user.DisplayName, user.RememberWhatIAte))
            .ToListAsync(cancellationToken);
        // A signed-in caller always has a user row, also after leaving: a miss here is a bug, not an unknown pick.
        var mine = people.Single(person => person.Id == me);
        return [mine, .. people.Where(person => person.Id != me).OrderByName(person => person.Name, person => person.Id)];
    }

    // The accepted members of a group, without the caller.
    internal static Task<int[]> AcceptedMembersAsync(RSipeDbContext database, int groupId, int me, CancellationToken cancellationToken) =>
        database.GroupMembers.AsNoTracking()
            .Where(member => member.GroupId == groupId && member.UserId != me && member.AcceptedAt != null)
            .Select(member => member.UserId)
            .ToArrayAsync(cancellationToken);
}
