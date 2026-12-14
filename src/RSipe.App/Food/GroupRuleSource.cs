using Microsoft.EntityFrameworkCore;
using RSipe.DAL;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;

namespace RSipe.App.Food;

/// <summary>What the default group of a member adds to the member's own rules, by ingredient id. See <see cref="GroupRuleSource"/>.</summary>
internal sealed record GroupRuleIds(int GroupId, string GroupName, DietLevel? Diet, Allergens Allergens, int[] AvoidIngredients);

/// <summary>
/// Reads the part of a member's default group for their checks: the group's extra rules, and the diet, avoid
/// allergens and avoid ingredients of the group's other members. The member's own rules are not in it, and nothing here
/// says which member a rule comes from. Dislikes are never read. Never logs a rule.
/// </summary>
internal static class GroupRuleSource
{
    /// <summary>
    /// Returns the part of the member's default group, or <see langword="null"/> for "only my own rules": no default
    /// group, or a group the member is not in (any more).
    /// </summary>
    public static async Task<GroupRuleIds?> ReadAsync(RSipeDbContext database, int me, CancellationToken cancellationToken)
    {
        var group = await (
            from user in database.Users.AsNoTracking()
            where user.Id == me && user.DefaultGroupId != null
            join row in database.Groups.AsNoTracking() on user.DefaultGroupId equals (int?)row.Id
            where database.GroupMembers.Any(member => member.GroupId == row.Id && member.UserId == me)
            select new { row.Id, row.Name, row.Diet })
            .FirstOrDefaultAsync(cancellationToken);
        if (group is null)
            return null;

        var others = database.GroupMembers.Where(member => member.GroupId == group.Id && member.UserId != me).Select(member => member.UserId);
        var diets = await database.Users.AsNoTracking()
            .Where(user => others.Contains(user.Id) && user.Diet != null)
            .Select(user => user.Diet!.Value)
            .ToListAsync(cancellationToken);
        var memberRules = await database.FoodRules.AsNoTracking()
            .Where(rule => others.Contains(rule.UserId) && rule.Kind != FoodRuleKind.DislikeIngredient)
            .Select(rule => new { rule.Kind, rule.IngredientId, rule.Allergen })
            .ToListAsync(cancellationToken);
        var extraRules = await database.GroupFoodRules.AsNoTracking()
            .Where(rule => rule.GroupId == group.Id)
            .Select(rule => new { rule.Kind, rule.IngredientId, rule.Allergen })
            .ToListAsync(cancellationToken);

        var rules = memberRules.Concat(extraRules).ToList();
        return new GroupRuleIds(
            group.Id,
            group.Name,
            diets.Aggregate(group.Diet, (strictest, diet) => FoodRuleMerge.Strictest(strictest, diet)),
            rules.Where(rule => rule.Kind == FoodRuleKind.AvoidAllergen).Aggregate(Allergens.None, (all, rule) => all | rule.Allergen!.Value),
            [.. rules.Where(rule => rule.Kind == FoodRuleKind.AvoidIngredient).Select(rule => rule.IngredientId!.Value).Distinct()]);
    }
}
