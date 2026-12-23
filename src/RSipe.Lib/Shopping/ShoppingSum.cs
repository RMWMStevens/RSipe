using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Shopping;

/// <summary>
/// Adds up the ingredient lines of the recipes on the shopping list, as each recipe reads (<see cref="ShoppingRecipe.Applied"/>:
/// its variation, with the member's swaps). Lines of the same catalogue
/// ingredient add up, across recipes and within one. Each line is scaled to the picked servings first
/// (<see cref="Scaling"/>, the same amounts as the recipe page shows), so a "don't scale" line keeps its written amount.
/// </summary>
/// <remarks>
/// Units that add up: g with kg, ml with l, and pieces with no unit (both are a count). A tablespoon, a
/// teaspoon and a pinch add up only with themselves, so "1 tbsp + 1 tsp" stays two amounts. A line without
/// an amount adds none. The lines come in the order of <see cref="SupermarketSection"/>, an ingredient
/// without a section last, and alphabetically within a section.
/// <para>
/// An ingredient with a pack size (<see cref="RecipeIngredientLine.Pack"/>) gets the whole packs that cover its
/// total in the pack's unit. The total counts as the line shows it, rounded to 0.01 (of a kg or l from 1000),
/// so a line that reads "500 g" never asks for a third pack of 250 g. Other units never count to packs.
/// </para>
/// </remarks>
public static class ShoppingSum
{
    // The order amounts show in: the count first, as the name follows it ("3 onions + 100 g").
    private static readonly Unit[] UnitOrder = [Unit.Piece, Unit.Gram, Unit.Millilitre, Unit.Tablespoon, Unit.Teaspoon, Unit.Pinch];

    /// <summary>
    /// Returns the lines for <paramref name="recipes"/>. A staple (<see cref="RecipeIngredientLine.IsStaple"/>) is a line
    /// only when its id is in <paramref name="movedStaples"/>; the others come back in
    /// <see cref="ShoppingResult.Staples"/>, in alphabetical order. <paramref name="language"/> ("nl" or "en") picks the
    /// names the order uses.
    /// </summary>
    public static ShoppingResult Of(IEnumerable<ShoppingRecipe> recipes, IReadOnlySet<int> movedStaples, string language)
    {
        var entries = new Dictionary<int, Entry>();
        foreach (var (recipe, picked, applied, _, _) in recipes)
        {
            // A value kept before batches, such as 26 pieces for a recipe of 25, sums as the batch value nearest to it.
            var servings = ServingRules.Fit(recipe.YieldUnit, recipe.YieldAmount, picked);
            foreach (var appliedLine in applied.Lines)
            {
                var line = appliedLine.Line;
                if (!entries.TryGetValue(line.Ingredient.Id, out var entry))
                {
                    entries[line.Ingredient.Id] = entry = new Entry(line);
                }

                entry.Add(recipe, servings, Scaling.Scale(line, recipe.YieldAmount, recipe.YieldUnit, servings), line.Unit, Replaced(appliedLine));
            }
        }

        // Ordinal: the client has no culture data (InvariantGlobalization), so a culture comparer would compare the same way.
        var comparer = StringComparer.OrdinalIgnoreCase;
        var lines = entries.Values.Select(entry => entry.ToLine()).ToList();
        var shown = lines.Where(line => !line.IsStaple || movedStaples.Contains(line.Ingredient.Id));
        return new ShoppingResult(
            [.. shown.OrderBy(line => line.Section).ThenBy(line => Name(line, language), comparer).ThenBy(line => line.Ingredient.Id)],
            [.. lines.Where(line => line.IsStaple && !movedStaples.Contains(line.Ingredient.Id))
                .OrderBy(line => Name(line, language), comparer).ThenBy(line => line.Ingredient.Id)]);
    }

    // What the line stands in place of: the swap's old ingredient, else the one the variation replaced.
    private static IngredientName? Replaced(AppliedLine line) =>
        line.Swap?.Was.Ingredient ?? (line.Kind == AppliedLineKind.Replaced ? line.InsteadOf : null);

    private static string Name(ShoppingLine line, string language) =>
        IngredientText.Name(line.Ingredient, null, Unit.None, language);

    // The unit a total uses, and how many of it one of the line's own unit is.
    private static (Unit Unit, decimal Factor) Normalize(Unit unit) => unit switch
    {
        Unit.None or Unit.Piece => (Unit.Piece, 1m),
        Unit.Kilogram => (Unit.Gram, 1000m),
        Unit.Litre => (Unit.Millilitre, 1000m),
        _ => (unit, 1m),
    };

    private sealed class Entry(RecipeIngredientLine first)
    {
        private readonly List<PartBuilder> _parts = [];

        public void Add(RecipeDetails recipe, decimal servings, decimal? amount, Unit unit, IngredientName? replaced)
        {
            var part = _parts.Find(other => other.Recipe.Id == recipe.Id);
            if (part is null)
            {
                _parts.Add(part = new PartBuilder(recipe, servings));
            }

            if (replaced is not null && !part.Replaced.Exists(other => other.Id == replaced.Id))
            {
                part.Replaced.Add(replaced);
            }

            if (amount is > 0)
            {
                var (total, factor) = Normalize(unit);
                part.Totals[total] = part.Totals.GetValueOrDefault(total) + (amount.Value * factor);
            }
        }

        public ShoppingLine ToLine()
        {
            var sum = new Dictionary<Unit, decimal>();
            foreach (var part in _parts)
            {
                foreach (var (unit, value) in part.Totals)
                {
                    sum[unit] = sum.GetValueOrDefault(unit) + value;
                }
            }

            return new ShoppingLine(
                first.Ingredient,
                first.ShopSection ?? SupermarketSection.Other,
                first.IsStaple,
                Amounts(sum),
                [.. _parts.Select(part => new ShoppingPart(part.Recipe.Id, part.Recipe.Name, part.Servings, part.Recipe.YieldAmount, part.Recipe.YieldUnit, Amounts(part.Totals), part.Replaced))],
                Packs(sum));
        }

        private ShoppingPacks? Packs(Dictionary<Unit, decimal> sum)
        {
            if (first.Pack is not { Amount: > 0 } pack || !sum.TryGetValue(pack.Unit, out var total))
                return null;

            var rounded = ShoppingLineText.Rounded(new ShoppingAmount(total, pack.Unit));
            var count = (int)Math.Ceiling(rounded / pack.Amount);
            return count > 0 ? new ShoppingPacks(count, pack) : null;
        }

        private static ShoppingAmount[] Amounts(Dictionary<Unit, decimal> totals) =>
            [.. UnitOrder.Where(totals.ContainsKey).Select(unit => new ShoppingAmount(totals[unit], unit))];
    }

    private sealed class PartBuilder(RecipeDetails recipe, decimal servings)
    {
        public RecipeDetails Recipe { get; } = recipe;

        public decimal Servings { get; } = servings;

        public Dictionary<Unit, decimal> Totals { get; } = [];

        public List<IngredientName> Replaced { get; } = [];
    }
}
