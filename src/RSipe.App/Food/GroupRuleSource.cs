using Microsoft.EntityFrameworkCore;
using RSipe.DAL;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Text;

namespace RSipe.App.Food;

/// <summary>The rules of one accepted, sharing member of a group, by ingredient id.</summary>
internal sealed record GroupPersonIds(int UserId, string Name, DietLevel? Diet, Allergens Allergens, int[] AvoidIngredients);

/// <summary>
/// What a group adds to the checks of one of its members, by ingredient id: the group's own extra rules, the rules of
/// each other member who accepted the group and shares their rules, and the names of those who do not count. See <see cref="GroupRuleSource"/>.
/// </summary>
internal sealed record GroupRuleIds(
    int GroupId,
    string GroupName,
    DietLevel? ExtraDiet,
    Allergens ExtraAllergens,
    int[] ExtraIngredients,
    GroupPersonIds[] People,
    string[] NotSharing,
    string[] Invited)
{
    /// <summary>The strictest diet of the extra rules and the people.</summary>
    public DietLevel? Diet => People.Aggregate(ExtraDiet, (strictest, person) => FoodRuleMerge.Strictest(strictest, person.Diet));

    /// <summary>Every allergen of the extra rules and the people.</summary>
    public Allergens Allergens => People.Aggregate(ExtraAllergens, (all, person) => all | person.Allergens);

    /// <summary>Every ingredient of the extra rules and the people, once.</summary>
    public int[] AvoidIngredients => [.. ExtraIngredients.Concat(People.SelectMany(person => person.AvoidIngredients)).Distinct()];
}

/// <summary>
/// Reads the part of a member's default group for their checks: the group's extra rules, and the diet, avoid
/// allergens and avoid ingredients of each other member who accepted the group and shares their rules. A member who has
/// not accepted yet, or who does not share, counts for nothing: only their name is read. The member's own rules are not
/// in it. Dislikes are never read. Never logs a rule.
/// </summary>
internal static class GroupRuleSource
{
    /// <summary>
    /// Returns the part of the member's default group, or <see langword="null"/> for "only my own rules": no default
    /// group, or a group the member has not accepted (any more).
    /// </summary>
    public static async Task<GroupRuleIds?> ReadAsync(RSipeDbContext database, int me, CancellationToken cancellationToken)
    {
        var group = await database.Groups.AsNoTracking()
            .Where(row => database.Users.Any(user => user.Id == me && user.DefaultGroupId == row.Id)
                && database.GroupMembers.Any(member => member.GroupId == row.Id && member.UserId == me && member.AcceptedAt != null))
            .Select(row => new GroupHead(row.Id, row.Name, row.Diet))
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
            .Select(row => new GroupHead(row.Id, row.Name, row.Diet))
            .FirstOrDefaultAsync(cancellationToken);
        return group is null ? null : await ReadAsync(database, me, group, cancellationToken);
    }

    // The group the member accepted: its name and diet, read by one of the two callers above.
    private sealed record GroupHead(int Id, string Name, DietLevel? Diet);

    private static async Task<GroupRuleIds> ReadAsync(RSipeDbContext database, int me, GroupHead group, CancellationToken cancellationToken)
    {
        var groupId = group.Id;
        var others = await database.GroupMembers.AsNoTracking()
            .Where(member => member.GroupId == groupId && member.UserId != me)
            .Join(database.Users, member => member.UserId, user => user.Id, (member, user) => new { user.Id, user.DisplayName, user.Diet, user.ShareFoodRules, Accepted = member.AcceptedAt != null })
            .ToListAsync(cancellationToken);
        var sharing = others.Where(person => person.Accepted && person.ShareFoodRules).ToList();
        var sharingIds = sharing.Select(person => person.Id).ToList();
        var memberRules = await database.FoodRules.AsNoTracking()
            .Where(rule => sharingIds.Contains(rule.UserId) && rule.Kind != FoodRuleKind.DislikeIngredient)
            .Select(rule => new { rule.UserId, rule.Kind, rule.IngredientId, rule.Allergen })
            .ToListAsync(cancellationToken);
        var extraRules = await database.GroupFoodRules.AsNoTracking()
            .Where(rule => rule.GroupId == groupId)
            .Select(rule => new { rule.Kind, rule.IngredientId, rule.Allergen })
            .ToListAsync(cancellationToken);

        var people = sharing
            .OrderBy(person => TextNormalizer.Normalize(person.DisplayName), StringComparer.Ordinal).ThenBy(person => person.Id)
            .Select(person =>
            {
                var rules = memberRules.Where(rule => rule.UserId == person.Id).ToList();
                return new GroupPersonIds(
                    person.Id,
                    person.DisplayName,
                    person.Diet,
                    rules.Where(rule => rule.Kind == FoodRuleKind.AvoidAllergen).Aggregate(Allergens.None, (all, rule) => all | rule.Allergen!.Value),
                    [.. rules.Where(rule => rule.Kind == FoodRuleKind.AvoidIngredient).Select(rule => rule.IngredientId!.Value)]);
            })
            .ToArray();

        return new GroupRuleIds(
            group.Id,
            group.Name,
            group.Diet,
            extraRules.Where(rule => rule.Kind == FoodRuleKind.AvoidAllergen).Aggregate(Allergens.None, (all, rule) => all | rule.Allergen!.Value),
            [.. extraRules.Where(rule => rule.Kind == FoodRuleKind.AvoidIngredient).Select(rule => rule.IngredientId!.Value)],
            people,
            Names(others.Where(person => person.Accepted && !person.ShareFoodRules), person => person.DisplayName, person => person.Id),
            Names(others.Where(person => !person.Accepted), person => person.DisplayName, person => person.Id));
    }

    // By the normalized name, so "Émile" sorts with the E names.
    private static string[] Names<T>(IEnumerable<T> people, Func<T, string> name, Func<T, int> id) =>
        [.. people.OrderBy(person => TextNormalizer.Normalize(name(person)), StringComparer.Ordinal).ThenBy(id).Select(name)];
}
