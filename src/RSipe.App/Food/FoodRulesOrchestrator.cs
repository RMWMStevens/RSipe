using Microsoft.EntityFrameworkCore;
using RSipe.App.Recipes;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;

namespace RSipe.App.Food;

/// <summary>
/// A member's food rules: their diet, their spice limit and their avoid and dislike rules. Every call works on the
/// caller's own rules (<c>me</c> comes from the session); no route takes a user id. Nothing here logs a rule, an
/// allergen, the diet or the spice limit.
/// </summary>
public sealed class FoodRulesOrchestrator(RSipeDbContext database, RecipeOrchestrator recipes)
{
    /// <summary>Returns the caller's rules, with the ingredients as their catalogue names.</summary>
    public async Task<FoodRules> GetAsync(int me, CancellationToken cancellationToken)
    {
        var user = await database.Users.AsNoTracking().Where(row => row.Id == me).Select(row => new { row.Diet, row.ShareFoodRules, row.RememberWhatIAte, row.SpiceMax }).FirstOrDefaultAsync(cancellationToken);
        var rules = await database.FoodRules.AsNoTracking().Where(rule => rule.UserId == me).OrderBy(rule => rule.Id).ToListAsync(cancellationToken);

        var ids = rules.Where(rule => rule.IngredientId is not null).Select(rule => rule.IngredientId!.Value).ToList();
        var names = (await database.Ingredients.AsNoTracking().Where(ingredient => ids.Contains(ingredient.Id)).ToListAsync(cancellationToken))
            .ToDictionary(ingredient => ingredient.Id, RecipeMapping.NameOf);

        return new FoodRules(
            user?.Diet,
            FoodRules.UnionOf(rules.Where(rule => rule.Kind == FoodRuleKind.AvoidAllergen).Select(rule => rule.Allergen)),
            [.. rules.Where(rule => rule.Kind == FoodRuleKind.AvoidIngredient).Select(rule => names[rule.IngredientId!.Value])],
            [.. rules.Where(rule => rule.Kind == FoodRuleKind.DislikeIngredient).Select(rule => names[rule.IngredientId!.Value])],
            user?.ShareFoodRules ?? true,
            user?.RememberWhatIAte ?? true,
            user?.SpiceMax ?? RecipeSpice.None);
    }

    /// <summary>
    /// Returns the caller's own rules and the part of the others eating (<paramref name="pick"/>; none is the default
    /// group), for the checks (see <see cref="GroupRuleSource"/>), or <see langword="null"/> for a pick the caller may
    /// not make. A rule's ingredient the caller may not see is left out: no recipe they can open has it.
    /// </summary>
    public async Task<CheckedFoodRules?> GetCheckedAsync(int me, EatingPick? pick, CancellationToken cancellationToken)
    {
        if (await GroupRuleSource.ReadAsync(database, me, pick, cancellationToken) is not { } eating)
            return null;

        var mine = await GetAsync(me, cancellationToken);
        return new CheckedFoodRules(mine, eating.Group is { } group ? await PartOfAsync(group, me, cancellationToken) : null);
    }

    /// <summary>
    /// Returns the part of group <paramref name="groupId"/> that the caller's checks would use, or <see langword="null"/>
    /// when the caller has not accepted the group. The group page shows it.
    /// </summary>
    internal async Task<GroupFoodRulePart?> GetGroupPartAsync(int me, int groupId, CancellationToken cancellationToken) =>
        await GroupRuleSource.ReadAsync(database, me, groupId, cancellationToken) is { } group ? await PartOfAsync(group, me, cancellationToken) : null;

    // Names the ingredients the caller may see, for the merged fields and for each person and the group.
    private async Task<GroupFoodRulePart> PartOfAsync(GroupRuleIds group, int me, CancellationToken cancellationToken)
    {
        int[] ids = [.. group.AvoidIngredients.Concat(group.People.SelectMany(person => person.DislikeIngredients)).Distinct()];
        var visible = (await VisibleNamesAsync(me, ids, cancellationToken)).ToDictionary(name => name.Id);
        IngredientName[] Named(IEnumerable<int> ids) => [.. ids.Where(visible.ContainsKey).Select(id => visible[id])];

        return new GroupFoodRulePart(group.GroupId, group.GroupName, group.Diet, group.Allergens, Named(group.AvoidIngredients))
        {
            SpiceMax = group.SpiceMax,
            Extra = new FoodRules(group.ExtraDiet, group.ExtraAllergens, Named(group.ExtraIngredients), [], SpiceMax: group.ExtraSpiceMax),
            People = [.. group.People.Select(person => new GroupPersonRules(person.UserId, person.Name, person.Diet, person.Allergens, Named(person.AvoidIngredients), person.SpiceMax) { DislikeIngredients = Named(person.DislikeIngredients) })],
            NotSharing = group.NotSharing,
            Invited = group.Invited,
        };
    }

    /// <summary>
    /// Returns the names of the catalogue ingredients in <paramref name="ids"/> that <paramref name="me"/> may see,
    /// in the order of the ids. An ingredient that only someone's draft uses is not shown to others.
    /// </summary>
    internal async Task<IngredientName[]> VisibleNamesAsync(int me, IReadOnlyCollection<int> ids, CancellationToken cancellationToken)
    {
        var found = (await recipes.VisibleIngredients(me).AsNoTracking().Where(ingredient => ids.Contains(ingredient.Id)).ToListAsync(cancellationToken))
            .ToDictionary(ingredient => ingredient.Id, RecipeMapping.NameOf);
        return [.. ids.Where(found.ContainsKey).Select(id => found[id])];
    }

    /// <summary>
    /// Replaces the caller's rules with <paramref name="save"/>. Returns the first rule the save breaks, or
    /// <see langword="null"/> when it is saved. An ingredient counts when the caller may see it in the
    /// catalogue, or has it in their rules already: someone whose ingredient became hidden can still save.
    /// <see cref="FoodRulesSave.RememberWhatIAte"/> off deletes the member's cooked rows in the same transaction.
    /// </summary>
    public async Task<FoodRuleProblem?> SaveAsync(int me, FoodRulesSave save, CancellationToken cancellationToken)
    {
        if (FoodRulesRules.Check(save) is { } problem)
            return problem;

        var ids = save.AvoidIngredients.Concat(save.DislikeIngredients).ToList();
        var visible = await recipes.VisibleIngredients(me).Where(ingredient => ids.Contains(ingredient.Id)).Select(ingredient => ingredient.Id).ToListAsync(cancellationToken);
        var own = await database.FoodRules
            .Where(rule => rule.UserId == me && rule.IngredientId != null && ids.Contains(rule.IngredientId.Value))
            .Select(rule => rule.IngredientId!.Value)
            .ToListAsync(cancellationToken);
        if (visible.Union(own).Count() != ids.Count)
            return FoodRuleProblem.UnknownIngredient;

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var user = await database.Users.FirstAsync(row => row.Id == me, cancellationToken);
        user.Diet = save.Diet;
        // A save without the field, from an older app, keeps the limit; "No limit" empties the column.
        if (save.SpiceMax is { } spiceMax)
        {
            user.SpiceMax = spiceMax == RecipeSpice.None ? null : spiceMax;
        }
        if (save.ShareWithGroups is { } share)
        {
            user.ShareFoodRules = share;
        }
        if (save.RememberWhatIAte is { } remember)
        {
            user.RememberWhatIAte = remember;
            // Off deletes what was kept about the member at once, in the same transaction as the switch, so a cooked
            // save that runs while it goes off either stores before this delete or sees the switch off and refuses.
            if (!remember)
            {
                await database.CookedMeals.Where(row => row.UserId == me).ExecuteDeleteAsync(cancellationToken);
            }
        }
        await database.FoodRules.Where(rule => rule.UserId == me).ExecuteDeleteAsync(cancellationToken);
        database.FoodRules.AddRange(save.AvoidIngredients.Select(id => new FoodRule { UserId = me, Kind = FoodRuleKind.AvoidIngredient, IngredientId = id }));
        database.FoodRules.AddRange(save.DislikeIngredients.Select(id => new FoodRule { UserId = me, Kind = FoodRuleKind.DislikeIngredient, IngredientId = id }));
        database.FoodRules.AddRange(FoodRulesRules.SingleAllergens
            .Where(allergen => save.AvoidAllergens.HasFlag(allergen))
            .Select(allergen => new FoodRule { UserId = me, Kind = FoodRuleKind.AvoidAllergen, Allergen = allergen }));
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return null;
    }
}
