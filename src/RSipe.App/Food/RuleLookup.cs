using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Food;

/// <summary>
/// The rules of the people eating that the recipe list needs: the diet, the avoided allergens, the avoided
/// ingredients and the spice limit, to mark and filter recipes, and the disliked ingredients of each person, to count them
/// (<see cref="Dislikers"/>; a dislike marks and hides nothing). They are the caller's own rules and the part of the
/// others (<see cref="GroupRuleSource"/>), which also gives <see cref="AudienceIds"/>: who counts as eating for the
/// cooked marks.
/// </summary>
internal sealed class RuleLookup(DietLevel? diet, Allergens allergens, int[] avoidedIngredients, int[] swappable, IReadOnlyList<IReadOnlySet<int>> dislikers, int[] audienceIds, RecipeSpice spiceMax)
{
    /// <summary>
    /// Reads what the recipe list needs of the rules of the people eating (<paramref name="pick"/>; none is the default
    /// group): the caller's own in one query, and the part of the others (<see cref="GroupRuleSource"/>), with the ids
    /// of the people eating. Returns <see langword="null"/> for a pick the caller may not make. No diet and no avoid
    /// rule gives an empty lookup; a spice limit does not count for that (<see cref="SpiceMax"/>).
    /// </summary>
    public static async Task<RuleLookup?> ReadAsync(RSipeDbContext database, int me, EatingPick? pick, CancellationToken cancellationToken)
    {
        if (await GroupRuleSource.ReadAsync(database, me, pick, cancellationToken) is not { } eating)
            return null;

        // A left join: the caller's row comes back once, or once per rule.
        var rows = await (
            from user in database.Users.AsNoTracking()
            where user.Id == me
            from rule in database.FoodRules.Where(rule => rule.UserId == user.Id).DefaultIfEmpty()
            select new { user.Diet, user.SpiceMax, Kind = rule == null ? null : (FoodRuleKind?)rule.Kind, IngredientId = rule == null ? null : rule.IngredientId, Allergen = rule == null ? null : rule.Allergen })
            .ToListAsync(cancellationToken);

        var diet = rows.FirstOrDefault()?.Diet;
        var spiceMax = rows.FirstOrDefault()?.SpiceMax ?? RecipeSpice.None;
        var allergens = FoodRules.UnionOf(rows.Where(row => row.Kind == FoodRuleKind.AvoidAllergen).Select(row => row.Allergen));
        var ingredients = rows.Where(row => row.Kind == FoodRuleKind.AvoidIngredient).Select(row => row.IngredientId!.Value).ToList();
        var disliked = new List<IReadOnlySet<int>> { rows.Where(row => row.Kind == FoodRuleKind.DislikeIngredient).Select(row => row.IngredientId!.Value).ToHashSet() };

        // The others add their part: the same merge as the client's checks (FoodRuleMerge).
        if (eating.Group is { } group)
        {
            diet = FoodRuleMerge.Strictest(diet, group.Diet);
            spiceMax = FoodRuleMerge.Lowest(spiceMax, group.SpiceMax);
            allergens |= group.Allergens;
            ingredients = [.. ingredients.Union(group.AvoidIngredients)];
            disliked.AddRange(group.People.Select(person => person.DislikeIngredients.ToHashSet()));
        }

        // Who counts as eating for the cooked marks: the caller and the accepted people of the pick, whether or not
        // they share their rules. "Only me", or no pick without an accepted default group, is the caller alone.
        int[] audience = eating.Group is { } others ? [me, .. others.AcceptedIds] : [me];
        return new RuleLookup(diet, allergens, [.. ingredients], await SwappableAsync(database, diet, allergens, [.. ingredients], cancellationToken),
            [.. disliked.Where(person => person.Count > 0)], audience, spiceMax);
    }

    /// <summary>
    /// The rules of the list's Diet and Without allergens filters, apart from the food rules of the people eating: the
    /// same swaps and labels, no ingredient rules, no dislikes, no spice limit and nobody eating. No filter gives an
    /// empty lookup.
    /// </summary>
    public static async Task<RuleLookup> ForFilterAsync(RSipeDbContext database, DietLevel? diet, Allergens allergens, CancellationToken cancellationToken) =>
        new(diet, allergens, [], await SwappableAsync(database, diet, allergens, [], cancellationToken), [], [], RecipeSpice.None);

    /// <summary>The lowest spice limit of the people eating, the caller included; <see cref="RecipeSpice.None"/> for none.</summary>
    public RecipeSpice SpiceMax => spiceMax;

    /// <summary>The ids of the people eating, the caller first: who the cooked marks of the list count for.</summary>
    public int[] AudienceIds => audienceIds;

    /// <summary>The disliked ingredient ids of each person eating who has any, the caller included.</summary>
    public IReadOnlyList<IReadOnlySet<int>> Dislikers => dislikers;

    /// <summary>
    /// The diet and avoid rules of the people eating as one set, for the checks in memory (<see cref="FitVariation"/>).
    /// An avoided ingredient holds its id alone, and the dislikes are not in it (<see cref="Dislikers"/>).
    /// </summary>
    public FoodRules Rules { get; } = new(diet, allergens, [.. avoidedIngredients.Select(id => new IngredientName(id, null, null, null, null))], []);

    /// <summary>True when the ingredient has a swap these rules allow.</summary>
    public bool HasSwap(IngredientName ingredient) => swappable.Contains(ingredient.Id);

    // The ingredients that have a swap whose new ingredient passes the rules: not avoided, and with the labels the rules need
    // (the same as FoodRuleCheck: an ingredient with no label for a rule is a Check, which no swap may be).
    private static async Task<int[]> SwappableAsync(RSipeDbContext database, DietLevel? level, Allergens avoidedAllergens, int[] avoided, CancellationToken cancellationToken)
    {
        if (level is null && avoidedAllergens == Allergens.None && avoided.Length == 0)
            return [];

        return await database.IngredientSwaps.AsNoTracking()
            .Join(database.Ingredients, swap => swap.ToIngredientId, ingredient => ingredient.Id, (swap, ingredient) => new { swap.FromIngredientId, To = ingredient })
            .Where(pair => !avoided.Contains(pair.To.Id)
                && (avoidedAllergens == Allergens.None || (pair.To.Allergens != null && (pair.To.Allergens & avoidedAllergens) == Allergens.None))
                && (level == null || (pair.To.Diet != null && pair.To.Diet <= level)))
            .Select(pair => pair.FromIngredientId)
            .Distinct()
            .ToArrayAsync(cancellationToken);
    }

    /// <summary>The caller has no diet and no avoid rule: no ingredient line breaks anything.</summary>
    public bool IsEmpty => diet is null && allergens == Allergens.None && avoidedIngredients.Length == 0;

    /// <summary>
    /// Returns what makes an ingredient line break the rules: an avoided ingredient, a known avoided
    /// allergen, or a known diet that the caller's diet does not allow (meat for a vegetarian). An ingredient with no labels breaks nothing,
    /// so the filter keeps its recipe.
    /// </summary>
    public Expression<Func<RecipeIngredient, bool>> Breaks()
    {
        var level = diet;
        var avoidedAllergens = allergens;
        var avoided = avoidedIngredients;
        return line => avoided.Contains(line.IngredientId)
            // The null test is explicit: EF reads "unknown is not None" as true, and an unknown label must break nothing.
            || (avoidedAllergens != Allergens.None && line.Ingredient.Allergens != null && (line.Ingredient.Allergens & avoidedAllergens) != Allergens.None)
            || (level != null && line.Ingredient.Diet > level);
    }

    /// <summary>
    /// Returns what makes an ingredient line a problem the swaps cannot solve: it breaks the rules (<see cref="Breaks"/>)
    /// and no swap of its ingredient fits.
    /// </summary>
    public Expression<Func<RecipeIngredient, bool>> BreaksWithoutSwap()
    {
        // The same test as Breaks: EF reads the lambda, so it can't call it.
        var level = diet;
        var avoidedAllergens = allergens;
        var avoided = avoidedIngredients;
        var replaceable = swappable;
        return line => (avoided.Contains(line.IngredientId)
                || (avoidedAllergens != Allergens.None && line.Ingredient.Allergens != null && (line.Ingredient.Allergens & avoidedAllergens) != Allergens.None)
                || (level != null && line.Ingredient.Diet > level))
            && !replaceable.Contains(line.IngredientId);
    }

    /// <summary>
    /// Returns what keeps a recipe out of the Diet and Without allergens filters for an ingredient line: it breaks them
    /// and no swap fits, or it does not break them and a label they need is not known.
    /// </summary>
    public Expression<Func<RecipeIngredient, bool>> BlocksFilter()
    {
        var level = diet;
        var avoidedAllergens = allergens;
        var replaceable = swappable;
        // The break test is true or false on every line (each column is null-checked), so no unknown label slips
        // through as a SQL null.
        return line =>
            (avoidedAllergens != Allergens.None && line.Ingredient.Allergens != null && (line.Ingredient.Allergens & avoidedAllergens) != Allergens.None)
                || (level != null && line.Ingredient.Diet != null && line.Ingredient.Diet > level)
                ? !replaceable.Contains(line.IngredientId)
                : (avoidedAllergens != Allergens.None && line.Ingredient.Allergens == null) || (level != null && line.Ingredient.Diet == null);
    }
}
