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
    /// each with the packs to take off: the packs its amounts need, rounded up, at most what the row holds. Rows of one
    /// ingredient are used in turn until the need is met, so a later one can get 0. A row without an amount gets all it
    /// holds. When the amounts can't be compared, the first row with an amount gets 1 and the others 0.
    /// </summary>
    public static IReadOnlyList<AtHomeUsed> Of(ShoppingRecipe cooked, IReadOnlyList<AtHomeItem> items)
    {
        // The shopping sum with nothing taken off: every ingredient, staples too, with its amounts in normalized units.
        var sum = ShoppingSum.Of([cooked], new HashSet<int>(), "en");
        var used = new Dictionary<int, int>();
        foreach (var line in sum.Lines.Concat(sum.Staples))
        {
            var need = line.Amounts.ToDictionary(amount => amount.Unit, ShoppingLineText.Rounded);
            var met = false;
            foreach (var item in items.Where(item => item.Ingredient?.Id == line.Ingredient.Id))
            {
                if (item.Pack is not { Amount: > 0 } pack)
                {
                    used[item.Id] = item.Count;
                }
                else if (met)
                {
                    used[item.Id] = 0;
                }
                else if (PacksNeeded(need, line.Ingredient, pack) is not { } needed)
                {
                    // Amounts that can't be compared: one pack of the first row.
                    used[item.Id] = 1;
                    met = true;
                }
                else
                {
                    // Rounded first, so a rest such as a third of a pack does not ask for one pack too many.
                    var wanted = (int)Math.Ceiling(Math.Round(needed, 6));
                    var packs = used[item.Id] = Math.Min(wanted, item.Count);
                    met = packs == wanted;
                    if (!met)
                    {
                        var rest = (needed - packs) / needed;
                        need = need.ToDictionary(pair => pair.Key, pair => pair.Value * rest);
                    }
                }
            }
        }

        return [.. items.Where(item => used.ContainsKey(item.Id)).Select(item => new AtHomeUsed(item, used[item.Id]))];
    }

    // How many packs hold the need, or null when the recipe gives no amount or the units can't be compared.
    private static decimal? PacksNeeded(Dictionary<Unit, decimal> need, IngredientName ingredient, PackSize pack)
    {
        if (need.Count == 0)
        {
            return null;
        }

        if (need.Count == 1 && need.TryGetValue(pack.Unit, out var same))
        {
            return same / pack.Amount;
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
