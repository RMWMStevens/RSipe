using RSipe.Lib.AtHome;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Shopping;

/// <summary>What is left to buy of one ingredient after what is at home, and what is at home.</summary>
public sealed record AtHomeSubtraction(
    bool Covered,
    IReadOnlyDictionary<Unit, decimal> Net,
    IReadOnlyList<ShoppingAmount> AtHome)
{
    /// <summary>What is at home counts as enough: the shopping list shows no line for the ingredient.</summary>
    public static AtHomeSubtraction Enough(IReadOnlyList<ShoppingAmount> atHome) =>
        new(true, new Dictionary<Unit, decimal>(), atHome);
}

/// <summary>
/// Takes off what is at home from what the recipes on the shopping list need, for one ingredient. Docs:
/// docs/features/at-home.md and docs/features/shopping-list-amounts.md.
/// </summary>
/// <remarks>
/// Same units subtract as they are. Different units compare through the grams of <see cref="LineWeight.Grams(Unit, decimal, IngredientNutrition?)"/>:
/// the grams per piece or per cup. When that cannot be done, when an item has no amount, or when the recipes give
/// none, what is at home counts as enough and the ingredient is covered. A remainder of different units keeps its
/// units, scaled by the part that is left.
/// </remarks>
public static class AtHomeSubtract
{
    /// <summary>
    /// Returns what is left of <paramref name="need"/> after the at-home <paramref name="rows"/> of
    /// <paramref name="ingredient"/>, and what is at home. <paramref name="need"/> and the result's
    /// <see cref="AtHomeSubtraction.Net"/> hold normalized units (pieces, grams, millilitres, spoons, pinches).
    /// </summary>
    public static AtHomeSubtraction Of(IReadOnlyDictionary<Unit, decimal> need, IngredientName ingredient, IReadOnlyList<AtHomeItem> rows)
    {
        // What is at home, per pack unit, before anything is taken off. All rows add up first, so the order
        // of the rows does not change the amount shown; an item without an amount counts as enough afterwards.
        var have = new Dictionary<Unit, decimal>();
        var withoutAmount = false;
        foreach (var row in rows)
        {
            if (row.Pack is not { Amount: > 0 } pack)
            {
                withoutAmount = true;
                continue;
            }

            have[pack.Unit] = have.GetValueOrDefault(pack.Unit) + (decimal)pack.Amount * row.Count;
        }

        var atHome = Amounts(have);
        if (withoutAmount)
        {
            // An item without an amount counts as enough.
            return AtHomeSubtraction.Enough(atHome);
        }

        if (need.Count == 0)
        {
            // The recipes give no amount: what is at home counts as enough.
            return AtHomeSubtraction.Enough(atHome);
        }

        var net = new Dictionary<Unit, decimal>(need);
        foreach (var (unit, wanted) in need)
        {
            if (!have.TryGetValue(unit, out var available) || available <= 0)
            {
                continue;
            }

            if (wanted > available)
            {
                net[unit] = wanted - available;
                have[unit] = 0;
            }
            else
            {
                net.Remove(unit);
                have[unit] = available - wanted;
            }
        }

        if (net.Count == 0)
        {
            return AtHomeSubtraction.Enough(atHome);
        }

        var left = have.Where(pair => pair.Value > 0).ToDictionary(pair => pair.Key, pair => pair.Value);
        if (left.Count == 0)
        {
            return new AtHomeSubtraction(false, net, atHome);
        }

        // Different units left on both sides: compare them through the grams.
        var needGrams = Grams(net, ingredient);
        var haveGrams = Grams(left, ingredient);
        if (needGrams is null || haveGrams is null)
        {
            // The amounts cannot be compared: what is at home counts as enough.
            return AtHomeSubtraction.Enough(atHome);
        }

        if (haveGrams >= needGrams)
        {
            return AtHomeSubtraction.Enough(atHome);
        }

        // The part that is left keeps the need's units, scaled by it.
        var factor = (needGrams.Value - haveGrams.Value) / needGrams.Value;
        return new AtHomeSubtraction(false, net.ToDictionary(pair => pair.Key, pair => pair.Value * factor), atHome);
    }

    private static decimal? Grams(IReadOnlyDictionary<Unit, decimal> totals, IngredientName ingredient)
    {
        decimal sum = 0;
        foreach (var (unit, amount) in totals)
        {
            if (LineWeight.Grams(unit, amount, ingredient.Nutrition) is not { } grams)
            {
                return null;
            }

            sum += grams;
        }

        return sum;
    }

    private static ShoppingAmount[] Amounts(Dictionary<Unit, decimal> totals) =>
        [.. totals.Where(pair => pair.Value > 0).OrderBy(pair => pair.Key).Select(pair => new ShoppingAmount(pair.Value, pair.Key))];
}
