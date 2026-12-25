using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;

namespace RSipe.Lib.AtHome;

/// <summary>One item of the At home list that a cooked recipe uses, with the packs the Cooked sheet fills in.</summary>
public sealed record AtHomeUsed(AtHomeItem Item, int Packs);

/// <summary>
/// Which items of the At home list a cooked recipe uses, and how much of each. Docs: docs/features/cooked-meals.md.
/// </summary>
public static class AtHomeCooked
{
    /// <summary>
    /// Returns the ingredient rows of <paramref name="items"/> that <paramref name="cooked"/> uses, in the list's order,
    /// each with the packs to take off: the packs its amounts need, rounded up, at most what the row holds. Rows in a
    /// unit of the need are used first, in turn; then the rows that compare with the rest through grams, so a row can
    /// get 0. A row without an amount gets all it holds. When no row with an amount gets a pack, the first one gets 1.
    /// </summary>
    public static IReadOnlyList<AtHomeUsed> Of(ShoppingRecipe cooked, IReadOnlyList<AtHomeItem> items)
    {
        // The shopping sum with nothing taken off: every ingredient, staples too, with its amounts in normalized units.
        var sum = ShoppingSum.Of([cooked], new HashSet<int>(), "en");
        var used = new Dictionary<int, int>();
        foreach (var line in sum.Lines.Concat(sum.Staples))
        {
            var need = line.Amounts.ToDictionary(amount => amount.Unit, ShoppingLineText.Rounded);
            var packed = new List<(AtHomeItem Item, PackSize Pack)>();
            foreach (var item in items.Where(item => item.Ingredient?.Id == line.Ingredient.Id))
            {
                if (item.Pack is { Amount: > 0 } pack)
                {
                    packed.Add((item, pack));
                }
                else
                {
                    used[item.Id] = item.Count;
                }
            }

            // Same units first, as the shopping list takes them off.
            foreach (var (item, pack) in packed)
            {
                if (need.TryGetValue(pack.Unit, out var wanted))
                {
                    var whole = Whole(wanted / pack.Amount);
                    var packs = used[item.Id] = Math.Min(whole, item.Count);
                    if (packs == whole)
                    {
                        need.Remove(pack.Unit);
                    }
                    else
                    {
                        need[pack.Unit] = wanted - (decimal)packs * pack.Amount;
                    }
                }
            }

            // Then the rest, through the grams.
            foreach (var (item, pack) in packed.Where(row => !used.ContainsKey(row.Item.Id)))
            {
                var packs = 0;
                if (PacksThroughGrams(need, line.Ingredient, pack) is { } needed)
                {
                    var whole = Whole(needed);
                    packs = Math.Min(whole, item.Count);
                    if (packs == whole)
                    {
                        need.Clear();
                    }
                    else
                    {
                        var rest = (needed - packs) / needed;
                        need = need.ToDictionary(pair => pair.Key, pair => pair.Value * rest);
                    }
                }

                used[item.Id] = packs;
            }

            if (packed.Count > 0 && packed.All(row => used[row.Item.Id] == 0))
            {
                used[packed[0].Item.Id] = 1;
            }
        }

        return [.. items.Where(item => used.ContainsKey(item.Id)).Select(item => new AtHomeUsed(item, used[item.Id]))];
    }

    // Rounded first, so a rest such as a third of a pack does not ask for one pack too many.
    private static int Whole(decimal packs) => (int)Math.Ceiling(Math.Round(packs, 6));

    // How many packs hold the need, or null when there is no need left or the units can't be compared.
    private static decimal? PacksThroughGrams(Dictionary<Unit, decimal> need, IngredientName ingredient, PackSize pack)
    {
        if (need.Count == 0)
        {
            return null;
        }

        decimal grams = 0;
        foreach (var (unit, amount) in need)
        {
            if (LineWeight.Grams(unit, amount, ingredient.Nutrition) is not { } weight)
            {
                return null;
            }

            grams += weight;
        }

        return LineWeight.Grams(pack.Unit, pack.Amount, ingredient.Nutrition) is { } packGrams && packGrams > 0
            ? grams / packGrams
            : null;
    }
}
