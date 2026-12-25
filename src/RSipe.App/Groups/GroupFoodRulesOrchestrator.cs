using Microsoft.EntityFrameworkCore;
using RSipe.App.Food;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Food;
using RSipe.Lib.Recipes;

namespace RSipe.App.Groups;

/// <summary>The outcome of reading or saving a group's extra food rules: the rules, or the rule the save breaks.</summary>
public sealed record GroupFoodRulesResult(GroupOutcome Outcome, FoodRules? Rules = null, FoodRuleProblem? Problem = null)
{
    public static GroupFoodRulesResult NotFound { get; } = new(GroupOutcome.NotFound);
}

/// <summary>
/// The extra food rules of a group, for the people it cooks for who don't use the app: a diet, a spice limit, allergens
/// and ingredients to avoid. Only the members who accepted the group read or save them; anyone else, an invited person
/// included, gets <see cref="GroupOutcome.NotFound"/>. Any such member may save. Nothing here logs a rule, an allergen,
/// the diet or the spice limit.
/// See docs/features/groups.md.
/// </summary>
public sealed class GroupFoodRulesOrchestrator(RSipeDbContext database, FoodRulesOrchestrator food)
{
    /// <summary>Returns the extra rules of the group, as the <see cref="FoodRules"/> shape with no dislikes.</summary>
    public async Task<GroupFoodRulesResult> GetAsync(int id, int me, CancellationToken cancellationToken)
    {
        if (!await IsMemberAsync(id, me, cancellationToken))
            return GroupFoodRulesResult.NotFound;

        return new GroupFoodRulesResult(GroupOutcome.Ok, await ReadAsync(id, me, cancellationToken));
    }

    /// <summary>
    /// Replaces the extra rules of the group with <paramref name="save"/>. An ingredient counts when the caller may see
    /// it in the catalogue; one that only someone's draft uses does not, and a rule already on such an ingredient is kept.
    /// </summary>
    public async Task<GroupFoodRulesResult> SaveAsync(int id, int me, GroupFoodRulesSave save, CancellationToken cancellationToken)
    {
        if (!await IsMemberAsync(id, me, cancellationToken))
            return GroupFoodRulesResult.NotFound;

        if (FoodRulesRules.Check(save.AsFoodRulesSave()) is { } problem)
            return new GroupFoodRulesResult(GroupOutcome.Invalid, Problem: problem);

        var ids = save.AvoidIngredients.ToList();
        if ((await food.VisibleNamesAsync(me, ids, cancellationToken)).Length != ids.Count)
            return new GroupFoodRulesResult(GroupOutcome.Invalid, Problem: FoodRuleProblem.UnknownIngredient);

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        // A rule on an ingredient the caller may not see (another member's draft ingredient) stays: the caller never saw it, so their save does not remove it.
        var heldIds = await database.GroupFoodRules.Where(rule => rule.GroupId == id && rule.IngredientId != null).Select(rule => rule.IngredientId!.Value).ToListAsync(cancellationToken);
        var visibleHeld = (await food.VisibleNamesAsync(me, heldIds, cancellationToken)).Select(name => name.Id).ToList();
        if (ids.Count + heldIds.Count - visibleHeld.Count > FoodRulesRules.IngredientsMax)
            return new GroupFoodRulesResult(GroupOutcome.Invalid, Problem: FoodRuleProblem.TooMany);

        await database.Groups.Where(group => group.Id == id).ExecuteUpdateAsync(set => set.SetProperty(group => group.Diet, save.Diet), cancellationToken);
        // A save without the field, from an older app, keeps the limit; "No limit" empties the column.
        if (save.SpiceMax is { } spiceMax)
        {
            var max = spiceMax == RecipeSpice.None ? (RecipeSpice?)null : spiceMax;
            await database.Groups.Where(group => group.Id == id).ExecuteUpdateAsync(set => set.SetProperty(group => group.SpiceMax, max), cancellationToken);
        }
        await database.GroupFoodRules.Where(rule => rule.GroupId == id && (rule.IngredientId == null || visibleHeld.Contains(rule.IngredientId.Value))).ExecuteDeleteAsync(cancellationToken);
        database.GroupFoodRules.AddRange(ids.Select(ingredient => new GroupFoodRule { GroupId = id, Kind = FoodRuleKind.AvoidIngredient, IngredientId = ingredient }));
        database.GroupFoodRules.AddRange(FoodRulesRules.SingleAllergens
            .Where(allergen => save.AvoidAllergens.HasFlag(allergen))
            .Select(allergen => new GroupFoodRule { GroupId = id, Kind = FoodRuleKind.AvoidAllergen, Allergen = allergen }));
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new GroupFoodRulesResult(GroupOutcome.Ok, await ReadAsync(id, me, cancellationToken));
    }

    private async Task<FoodRules> ReadAsync(int id, int me, CancellationToken cancellationToken)
    {
        var head = await database.Groups.AsNoTracking().Where(group => group.Id == id).Select(group => new { group.Diet, group.SpiceMax }).FirstOrDefaultAsync(cancellationToken);
        var rules = await database.GroupFoodRules.AsNoTracking().Where(rule => rule.GroupId == id).OrderBy(rule => rule.Id).ToListAsync(cancellationToken);
        var names = await food.VisibleNamesAsync(me, [.. rules.Where(rule => rule.IngredientId is not null).Select(rule => rule.IngredientId!.Value)], cancellationToken);
        return new FoodRules(
            head?.Diet,
            FoodRules.UnionOf(rules.Where(rule => rule.Kind == FoodRuleKind.AvoidAllergen).Select(rule => rule.Allergen)),
            names,
            [],
            SpiceMax: head?.SpiceMax ?? RecipeSpice.None);
    }

    // Only a member who accepted the group; an invited person gets NotFound, like anyone else.
    private Task<bool> IsMemberAsync(int id, int userId, CancellationToken cancellationToken) =>
        GroupOrchestrator.IsMemberAsync(database, id, userId, cancellationToken);
}
