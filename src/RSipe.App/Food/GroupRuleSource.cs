using Microsoft.EntityFrameworkCore;
using RSipe.DAL;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Food;

/// <summary>The rules and dislikes of one sharing person, by ingredient id.</summary>
internal sealed record GroupPersonIds(int UserId, string Name, DietLevel? Diet, Allergens Allergens, int[] AvoidIngredients, int[] DislikeIngredients, RecipeSpice SpiceMax);

/// <summary>
/// What the others eating add to the checks of a member, by ingredient id: a group's own extra rules, the rules of each
/// person who shares their rules, and the names of those who do not count. <see cref="AcceptedIds"/> are the accepted
/// people, whether or not they share their rules: who counts as eating. See <see cref="GroupRuleSource"/>.
/// A pick of people is not a group: its <paramref name="GroupId"/> is 0, its name is empty and it has no extra rules.
/// </summary>
internal sealed record GroupRuleIds(
    int GroupId,
    string GroupName,
    DietLevel? ExtraDiet,
    Allergens ExtraAllergens,
    int[] ExtraIngredients,
    GroupPersonIds[] People,
    int[] AcceptedIds,
    string[] NotSharing,
    string[] Invited,
    RecipeSpice ExtraSpiceMax)
{
    /// <summary>The lowest spice limit of the extra rules and the people.</summary>
    public RecipeSpice SpiceMax => People.Aggregate(ExtraSpiceMax, (lowest, person) => FoodRuleMerge.Lowest(lowest, person.SpiceMax));

    /// <summary>The strictest diet of the extra rules and the people.</summary>
    public DietLevel? Diet => People.Aggregate(ExtraDiet, (strictest, person) => FoodRuleMerge.Strictest(strictest, person.Diet));

    /// <summary>Every allergen of the extra rules and the people.</summary>
    public Allergens Allergens => People.Aggregate(ExtraAllergens, (all, person) => all | person.Allergens);

    /// <summary>Every ingredient of the extra rules and the people, once.</summary>
    public int[] AvoidIngredients => [.. ExtraIngredients.Concat(People.SelectMany(person => person.AvoidIngredients)).Distinct()];
}

/// <summary>What a pick adds to the member's own rules: <paramref name="Group"/> is null for only their own rules.</summary>
internal sealed record EatingRules(GroupRuleIds? Group);

/// <summary>
/// Reads who else is eating, for a member's checks: a group's extra rules, and the diet, spice limit, avoid allergens,
/// avoid ingredients and dislikes of each other person who shares their rules. A person who has not accepted the group yet, or
/// who does not share, counts for nothing: only their name is read. The member's own rules are not in it. Never logs a rule.
/// </summary>
internal static class GroupRuleSource
{
    /// <summary>
    /// Returns what <paramref name="pick"/> adds, or <see langword="null"/> for a pick the member may not make: a group
    /// they have not accepted, or a person who shares no accepted group with them. Both look like an unknown id. No pick
    /// is the default group.
    /// </summary>
    public static async Task<EatingRules?> ReadAsync(RSipeDbContext database, int me, EatingPick? pick, CancellationToken cancellationToken)
    {
        if (pick is null)
            return new EatingRules(await ReadAsync(database, me, cancellationToken));
        if (pick.IsOnlyMe)
            return new EatingRules(null);

        var group = pick.GroupId is { } id
            ? await ReadAsync(database, me, id, cancellationToken)
            : await ReadPeopleAsync(database, me, pick.People, cancellationToken);
        return group is null ? null : new EatingRules(group);
    }

    /// <summary>
    /// Returns the part of the member's default group, or <see langword="null"/> for "only my own rules": no default
    /// group, or a group the member has not accepted (any more).
    /// </summary>
    public static async Task<GroupRuleIds?> ReadAsync(RSipeDbContext database, int me, CancellationToken cancellationToken)
    {
        var group = await database.Groups.AsNoTracking()
            .Where(row => database.Users.Any(user => user.Id == me && user.DefaultGroupId == row.Id)
                && database.GroupMembers.Any(member => member.GroupId == row.Id && member.UserId == me && member.AcceptedAt != null))
            .Select(row => new GroupHead(row.Id, row.Name, row.Diet, row.SpiceMax))
            .FirstOrDefaultAsync(cancellationToken);
        return group is null ? null : await ReadAsync(database, me, group, cancellationToken);
    }

    /// <summary>
    /// Returns what group <paramref name="groupId"/> adds for <paramref name="me"/>, or <see langword="null"/> when
    /// the member has not accepted that group.
    /// </summary>
    public static async Task<GroupRuleIds?> ReadAsync(RSipeDbContext database, int me, int groupId, CancellationToken cancellationToken)
    {
        var group = await database.Groups.AsNoTracking()
            .Where(row => row.Id == groupId && database.GroupMembers.Any(member => member.GroupId == groupId && member.UserId == me && member.AcceptedAt != null))
            .Select(row => new GroupHead(row.Id, row.Name, row.Diet, row.SpiceMax))
            .FirstOrDefaultAsync(cancellationToken);
        return group is null ? null : await ReadAsync(database, me, group, cancellationToken);
    }

    // The group the member accepted: its name, diet and spice limit, read by one of the two callers above.
    private sealed record GroupHead(int Id, string Name, DietLevel? Diet, RecipeSpice? SpiceMax);

    // One other person: a member of the group picked, or a person picked.
    private sealed record Person(int Id, string Name, DietLevel? Diet, bool Shares, bool Accepted, RecipeSpice? SpiceMax);

    private static async Task<GroupRuleIds> ReadAsync(RSipeDbContext database, int me, GroupHead group, CancellationToken cancellationToken)
    {
        var groupId = group.Id;
        var others = (await database.GroupMembers.AsNoTracking()
                .Where(member => member.GroupId == groupId && member.UserId != me)
                .Join(database.Users, member => member.UserId, user => user.Id, (member, user) => new { user.Id, user.DisplayName, user.Diet, user.ShareFoodRules, user.SpiceMax, Accepted = member.AcceptedAt != null })
                .ToListAsync(cancellationToken))
            .Select(row => new Person(row.Id, row.DisplayName, row.Diet, row.ShareFoodRules, row.Accepted, row.SpiceMax))
            .ToList();
        var extraRules = await database.GroupFoodRules.AsNoTracking()
            .Where(rule => rule.GroupId == groupId)
            .Select(rule => new { rule.Kind, rule.IngredientId, rule.Allergen })
            .ToListAsync(cancellationToken);
        var (people, notSharing, invited) = await RulesOfAsync(database, others, cancellationToken);

        return new GroupRuleIds(
            group.Id,
            group.Name,
            group.Diet,
            FoodRules.UnionOf(extraRules.Where(rule => rule.Kind == FoodRuleKind.AvoidAllergen).Select(rule => rule.Allergen)),
            [.. extraRules.Where(rule => rule.Kind == FoodRuleKind.AvoidIngredient).Select(rule => rule.IngredientId!.Value)],
            people,
            [.. others.Where(person => person.Accepted).Select(person => person.Id)],
            notSharing,
            invited,
            group.SpiceMax ?? RecipeSpice.None);
    }

    // The people picked, when each of them shares an accepted group with the member; else null.
    private static async Task<GroupRuleIds?> ReadPeopleAsync(RSipeDbContext database, int me, IReadOnlyList<int> ids, CancellationToken cancellationToken)
    {
        var wanted = ids.ToList();
        var others = (await database.Users.AsNoTracking()
                .Where(user => wanted.Contains(user.Id) && user.Id != me
                    && database.GroupMembers.Any(other => other.UserId == user.Id && other.AcceptedAt != null
                        && database.GroupMembers.Any(mine => mine.UserId == me && mine.GroupId == other.GroupId && mine.AcceptedAt != null)))
                .Select(user => new { user.Id, user.DisplayName, user.Diet, user.ShareFoodRules, user.SpiceMax })
                .ToListAsync(cancellationToken))
            .Select(row => new Person(row.Id, row.DisplayName, row.Diet, row.ShareFoodRules, true, row.SpiceMax))
            .ToList();
        if (others.Count != wanted.Count)
            return null;

        var (people, notSharing, invited) = await RulesOfAsync(database, others, cancellationToken);
        return new GroupRuleIds(0, "", null, Allergens.None, [], people, [.. others.Select(person => person.Id)], notSharing, invited, RecipeSpice.None);
    }

    // The rules and dislikes of the accepted people who share, and the names of the others.
    private static async Task<(GroupPersonIds[] People, string[] NotSharing, string[] Invited)> RulesOfAsync(
        RSipeDbContext database, List<Person> others, CancellationToken cancellationToken)
    {
        var sharing = others.Where(person => person.Accepted && person.Shares).ToList();
        var sharingIds = sharing.Select(person => person.Id).ToList();
        var memberRules = await database.FoodRules.AsNoTracking()
            .Where(rule => sharingIds.Contains(rule.UserId))
            .Select(rule => new { rule.UserId, rule.Kind, rule.IngredientId, rule.Allergen })
            .ToListAsync(cancellationToken);

        var people = sharing
            .OrderByName(person => person.Name, person => person.Id)
            .Select(person =>
            {
                var rules = memberRules.Where(rule => rule.UserId == person.Id).ToList();
                return new GroupPersonIds(
                    person.Id,
                    person.Name,
                    person.Diet,
                    FoodRules.UnionOf(rules.Where(rule => rule.Kind == FoodRuleKind.AvoidAllergen).Select(rule => rule.Allergen)),
                    [.. rules.Where(rule => rule.Kind == FoodRuleKind.AvoidIngredient).Select(rule => rule.IngredientId!.Value)],
                    [.. rules.Where(rule => rule.Kind == FoodRuleKind.DislikeIngredient).Select(rule => rule.IngredientId!.Value)],
                    person.SpiceMax ?? RecipeSpice.None);
            })
            .ToArray();

        return (people,
            Names(others.Where(person => person.Accepted && !person.Shares)),
            Names(others.Where(person => !person.Accepted)));
    }

    private static string[] Names(IEnumerable<Person> people) =>
        [.. people.OrderByName(person => person.Name, person => person.Id).Select(person => person.Name)];
}
