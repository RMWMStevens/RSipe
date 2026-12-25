using RSipe.Lib.Shopping;

namespace RSipe.Lib.Offers;

/// <summary>One line of the shopping list, as the offers call reads it: the ingredient, its total and the day it is shopped for.</summary>
/// <param name="Day">The day, or <see langword="null"/> for today.</param>
public sealed record OffersListLine(int IngredientId, ShoppingAmount[] Amounts, DateOnly? Day);

/// <summary>
/// The body of <c>POST /api/v1/offers/list</c>: the lines of the shopping list. The answer is a
/// <see cref="RecipeOffersResponse"/> with the chosen offer of each line that has one.
/// </summary>
public sealed record OffersListRequest(OffersListLine[] Lines)
{
    /// <summary>At most this many lines: 20 recipes of 100 ingredients.</summary>
    public const int LinesMax = 2000;

    // A total has one amount per unit it can add up in.
    private const int AmountsMax = 6;

    private const decimal AmountMax = 1_000_000m;

    /// <summary>
    /// Makes the request for <paramref name="lines"/>. A line's day is the earliest of its recipes' days
    /// (<see cref="ShoppingPick.ShoppingDay"/>), and <see langword="null"/> when one of them has none. A line without an
    /// amount is left out: it is never a main ingredient. So is an ingredient typed new in a recipe or edit that waits on this
    /// device (its id is below 1): the server does not know it.
    /// </summary>
    public static OffersListRequest Of(IEnumerable<ShoppingLine> lines, IReadOnlyList<ShoppingPick> picks)
    {
        var days = picks.ToDictionary(pick => pick.RecipeId, pick => pick.ShoppingDay);
        return new OffersListRequest(
        [
            .. lines.Where(line => line.Ingredient.Id > 0 && line.Amounts.Count > 0)
                .Select(line => new OffersListLine(line.Ingredient.Id, [.. line.Amounts], DayOf(line, days))),
        ]);
    }

    private static DateOnly? DayOf(ShoppingLine line, Dictionary<int, DateOnly?> days)
    {
        DateOnly? earliest = null;
        foreach (var part in line.Parts)
        {
            if (days.GetValueOrDefault(part.RecipeId) is not { } day)
                return null;

            if (earliest is null || day < earliest)
            {
                earliest = day;
            }
        }

        return earliest;
    }

    /// <summary>True when the server takes this request.</summary>
    public bool IsValid() =>
        Lines is { Length: <= LinesMax }
        && Lines.All(line => line is { IngredientId: >= 1, Amounts: { Length: <= AmountsMax } }
            && line.Amounts.All(amount => amount is { Value: > 0 and <= AmountMax } && Enum.IsDefined(amount.Unit)))
        && Lines.Select(line => line.IngredientId).Distinct().Count() == Lines.Length;
}
