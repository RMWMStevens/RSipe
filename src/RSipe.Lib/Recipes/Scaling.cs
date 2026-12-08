namespace RSipe.Lib.Recipes;

/// <summary>
/// Scales an ingredient amount to another yield and rounds it to a step that fits its unit, so 150 g
/// for 4 people becomes 225 g for 6, and 3 tablespoons become 4½.
/// </summary>
/// <remarks>
/// The rounding steps: g and ml to 0.5 below 10, to 1 from 10 to 100, and to 5 above 100; kg and l to
/// 0.05; spoons, pinches, pieces and amounts without a unit to a quarter. An amount above zero never
/// rounds to zero: it becomes the smallest step of its unit.
/// </remarks>
public static class Scaling
{
    /// <summary>
    /// Returns <paramref name="amount"/> for <paramref name="targetYield"/> instead of
    /// <paramref name="recipeYield"/>, rounded. At the recipe's own yield it returns the amount as the
    /// author wrote it.
    /// </summary>
    public static decimal Scale(decimal amount, Unit unit, int recipeYield, int targetYield)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(recipeYield, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(targetYield, 1);

        if (recipeYield == targetYield)
            return amount;

        return Round(amount * targetYield / recipeYield, unit);
    }

    /// <summary>Returns the amount of a line at <paramref name="targetYield"/>, or as written when it doesn't scale.</summary>
    public static decimal? Scale(RecipeIngredientLine line, int recipeYield, int targetYield)
    {
        ArgumentNullException.ThrowIfNull(line);
        return line is { Amount: { } amount, DontScale: false } ? Scale(amount, line.Unit, recipeYield, targetYield) : line.Amount;
    }

    internal static decimal Round(decimal value, Unit unit)
    {
        var step = StepFor(value, unit);
        var rounded = Math.Round(value / step, MidpointRounding.AwayFromZero) * step;
        return rounded == 0 && value > 0 ? step : rounded;
    }

    private static decimal StepFor(decimal value, Unit unit) => unit switch
    {
        Unit.Gram or Unit.Millilitre => value switch
        {
            < 10 => 0.5m,
            <= 100 => 1m,
            _ => 5m,
        },
        Unit.Kilogram or Unit.Litre => 0.05m,
        _ => 0.25m,
    };
}
