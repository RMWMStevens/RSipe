using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Shopping;

/// <summary>A loaded recipe on the shopping list, at the servings the cook picked.</summary>
public sealed record ShoppingRecipe(RecipeDetails Recipe, int Servings);

/// <summary>
/// An amount in the unit a total uses: <see cref="Unit.Piece"/> (also for no unit), <see cref="Unit.Gram"/>,
/// <see cref="Unit.Millilitre"/>, <see cref="Unit.Tablespoon"/>, <see cref="Unit.Teaspoon"/> or <see cref="Unit.Pinch"/>.
/// </summary>
public sealed record ShoppingAmount(decimal Value, Unit Unit);

/// <summary>What one recipe needs of an ingredient, at its servings.</summary>
public sealed record ShoppingPart(int RecipeId, string RecipeName, int Servings, YieldUnit YieldUnit, IReadOnlyList<ShoppingAmount> Amounts);

/// <summary>One ingredient on the list: its total, and what each recipe needs of it.</summary>
public sealed record ShoppingLine(
    IngredientName Ingredient,
    SupermarketSection Section,
    bool IsStaple,
    IReadOnlyList<ShoppingAmount> Amounts,
    IReadOnlyList<ShoppingPart> Parts);

/// <summary>The lines of the list in the order of the screen, and the staples the cook has not moved onto it.</summary>
public sealed record ShoppingResult(IReadOnlyList<ShoppingLine> Lines, IReadOnlyList<ShoppingLine> Staples);

/// <summary>
/// Adds up the ingredient lines of the recipes on the shopping list. Lines of the same catalogue
/// ingredient add up, across recipes and within one. Each line is scaled to the picked servings first
/// (<see cref="Scaling"/>), so a "don't scale" line keeps its written amount.
/// </summary>
/// <remarks>
/// Units that add up: g with kg, ml with l, and pieces with no unit (both are a count). A tablespoon, a
/// teaspoon and a pinch add up only with themselves, so "1 tbsp + 1 tsp" stays two amounts. A line without
/// an amount adds none. The lines come in the order of <see cref="SupermarketSection"/>, an ingredient
/// without a section last, and alphabetically within a section.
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
        foreach (var (recipe, servings) in recipes)
        {
            foreach (var line in recipe.Ingredients)
            {
                if (!entries.TryGetValue(line.Ingredient.Id, out var entry))
                    entries[line.Ingredient.Id] = entry = new Entry(line);

                entry.Add(recipe, servings, Scaling.Scale(line, recipe.YieldAmount, servings), line.Unit);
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

        public void Add(RecipeDetails recipe, int servings, decimal? amount, Unit unit)
        {
            var part = _parts.Find(other => other.Recipe.Id == recipe.Id);
            if (part is null)
                _parts.Add(part = new PartBuilder(recipe, servings));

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
                    sum[unit] = sum.GetValueOrDefault(unit) + value;
            }

            return new ShoppingLine(
                first.Ingredient,
                first.ShopSection ?? SupermarketSection.Other,
                first.IsStaple,
                Amounts(sum),
                [.. _parts.Select(part => new ShoppingPart(part.Recipe.Id, part.Recipe.Name, part.Servings, part.Recipe.YieldUnit, Amounts(part.Totals)))]);
        }

        private static ShoppingAmount[] Amounts(Dictionary<Unit, decimal> totals) =>
            [.. UnitOrder.Where(totals.ContainsKey).Select(unit => new ShoppingAmount(totals[unit], unit))];
    }

    private sealed class PartBuilder(RecipeDetails recipe, int servings)
    {
        public RecipeDetails Recipe { get; } = recipe;

        public int Servings { get; } = servings;

        public Dictionary<Unit, decimal> Totals { get; } = [];
    }
}
