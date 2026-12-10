using Microsoft.EntityFrameworkCore;
using RSipe.App.Recipes;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;

namespace RSipe.App.Food;

/// <summary>
/// A member's food rules: their diet and their avoid and dislike rules. Every call is about the caller's
/// own rules: no call takes a user id. Nothing here logs a rule, an allergen or the diet.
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
        database.FoodRules.AddRange(Enum.GetValues<Allergens>()
            .Where(allergen => allergen != Allergens.None && save.AvoidAllergens.HasFlag(allergen))
            .Select(allergen => new FoodRule { UserId = me, Kind = FoodRuleKind.AvoidAllergen, Allergen = allergen }));
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return null;
    }

    /// <summary>
    /// Reads what the recipe list needs of the caller's rules, in one query. A caller with no diet and
    /// no avoid rule gives an empty lookup.
    /// </summary>
    internal static async Task<RuleLookup> LookupAsync(RSipeDbContext database, int me, CancellationToken cancellationToken)
    {
        // A left join: the caller's row comes back once, or once per rule.
        var rows = await (
            from user in database.Users.AsNoTracking()
            where user.Id == me
            from rule in database.FoodRules.Where(rule => rule.UserId == user.Id && rule.Kind != FoodRuleKind.DislikeIngredient).DefaultIfEmpty()
            select new { user.Diet, Kind = rule == null ? null : (FoodRuleKind?)rule.Kind, IngredientId = rule == null ? null : rule.IngredientId, Allergen = rule == null ? null : rule.Allergen })
            .ToListAsync(cancellationToken);

        return new RuleLookup(
            rows.FirstOrDefault()?.Diet,
            rows.Where(row => row.Kind == FoodRuleKind.AvoidAllergen).Aggregate(Allergens.None, (all, row) => all | row.Allergen!.Value),
            [.. rows.Where(row => row.Kind == FoodRuleKind.AvoidIngredient).Select(row => row.IngredientId!.Value)]);
    }
}
