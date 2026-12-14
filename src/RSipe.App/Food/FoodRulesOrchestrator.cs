using Microsoft.EntityFrameworkCore;
using RSipe.App.Recipes;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Food;

/// <summary>
/// A member's food rules: their diet and their avoid and dislike rules. Every call works on the caller's own
/// rules (<c>me</c> comes from the session); no route takes a user id. Nothing here logs a rule, an allergen or the diet.
/// </summary>
public sealed class FoodRulesOrchestrator(RSipeDbContext database, RecipeOrchestrator recipes)
{
    /// <summary>Returns the caller's rules, with the ingredients as their catalogue names.</summary>
    public async Task<FoodRules> GetAsync(int me, CancellationToken cancellationToken)
    {
        var diet = await database.Users.AsNoTracking().Where(user => user.Id == me).Select(user => user.Diet).FirstOrDefaultAsync(cancellationToken);
        var rules = await database.FoodRules.AsNoTracking().Where(rule => rule.UserId == me).OrderBy(rule => rule.Id).ToListAsync(cancellationToken);

        var ids = rules.Where(rule => rule.IngredientId is not null).Select(rule => rule.IngredientId!.Value).ToList();
        var names = (await database.Ingredients.AsNoTracking().Where(ingredient => ids.Contains(ingredient.Id)).ToListAsync(cancellationToken))
            .ToDictionary(ingredient => ingredient.Id, RecipeOrchestrator.NameOf);

        return new FoodRules(
            diet,
            rules.Where(rule => rule.Kind == FoodRuleKind.AvoidAllergen).Aggregate(Allergens.None, (all, rule) => all | rule.Allergen!.Value),
            [.. rules.Where(rule => rule.Kind == FoodRuleKind.AvoidIngredient).Select(rule => names[rule.IngredientId!.Value])],
            [.. rules.Where(rule => rule.Kind == FoodRuleKind.DislikeIngredient).Select(rule => names[rule.IngredientId!.Value])]);
    }

    /// <summary>
    /// Returns the caller's own rules and the part of their default group, for the checks (see <see cref="GroupRuleSource"/>).
    /// A rule's ingredient the caller may not see is left out of the group part: no recipe they can open has it.
    /// </summary>
    public async Task<CheckedFoodRules> GetCheckedAsync(int me, CancellationToken cancellationToken)
    {
        var mine = await GetAsync(me, cancellationToken);
        if (await GroupRuleSource.ReadAsync(database, me, cancellationToken) is not { } group)
            return new CheckedFoodRules(mine, null);

        var names = await VisibleNamesAsync(me, group.AvoidIngredients, cancellationToken);
        return new CheckedFoodRules(mine, new GroupFoodRulePart(group.GroupId, group.GroupName, group.Diet, group.Allergens, names));
    }

    /// <summary>
    /// Returns the names of the catalogue ingredients in <paramref name="ids"/> that <paramref name="me"/> may see,
    /// in the order of the ids. An ingredient that only someone's draft uses is not shown to others.
    /// </summary>
    internal async Task<IngredientName[]> VisibleNamesAsync(int me, IReadOnlyCollection<int> ids, CancellationToken cancellationToken)
    {
        var found = (await recipes.VisibleIngredients(me).AsNoTracking().Where(ingredient => ids.Contains(ingredient.Id)).ToListAsync(cancellationToken))
            .ToDictionary(ingredient => ingredient.Id, RecipeOrchestrator.NameOf);
        return [.. ids.Where(found.ContainsKey).Select(id => found[id])];
    }

    /// <summary>
    /// Replaces the caller's rules with <paramref name="save"/>. Returns the first rule the save breaks, or
    /// <see langword="null"/> when it is saved. An ingredient counts when the caller may see it in the
    /// catalogue, or has it in their rules already: someone whose ingredient became hidden can still save.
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
