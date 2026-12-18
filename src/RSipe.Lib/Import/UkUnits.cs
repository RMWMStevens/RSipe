using RSipe.Lib.Recipes;

namespace RSipe.Lib.Import;

/// <summary>
/// The UK (imperial) volumes that differ from the US ones. The factors are the Weights and Measures
/// Act 1985, Schedule 1: a pint is 568.26125 ml, a quart 2 pints, a gallon 8 pints, a fluid ounce a
/// twentieth of a pint.
/// </summary>
public static class UkUnits
{
    public const decimal MillilitresPerPint = 568.26125m;
    public const decimal MillilitresPerQuart = 2 * MillilitresPerPint;
    public const decimal MillilitresPerGallon = 8 * MillilitresPerPint;
    public const decimal MillilitresPerFluidOunce = MillilitresPerPint / 20;

    /// <summary>
    /// Returns the UK value of <paramref name="amount"/> of a US unit, or <see langword="null"/> when
    /// the UK unit is the same (a cup, ounce, pound or stick has no UK twin here).
    /// </summary>
    public static UkValue? Of(decimal amount, UsUnit unit) => unit switch
    {
        UsUnit.Pint => Value(amount * MillilitresPerPint, unit),
        UsUnit.Quart => Value(amount * MillilitresPerQuart, unit),
        UsUnit.Gallon => Value(amount * MillilitresPerGallon, unit),
        UsUnit.FluidOunce => Value(amount * MillilitresPerFluidOunce, unit),
        _ => null,
    };

    private static UkValue Value(decimal millilitres, UsUnit unit) => new(unit, Scaling.Round(millilitres, Unit.Millilitre));
}
