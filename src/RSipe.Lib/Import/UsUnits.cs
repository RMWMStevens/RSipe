using RSipe.Lib.Recipes;

namespace RSipe.Lib.Import;

/// <summary>A US unit that an import turns into a metric one.</summary>
public enum UsUnit
{
    None = 0,
    Cup,
    FluidOunce,
    Ounce,
    Pound,
    StickOfButter,
}

/// <summary>
/// Turns US units into metric ones, as the metric-only rule says. The factors are the US customary
/// ones by definition: NIST Handbook 44, Appendix C (1 lb = 453.59237 g, 1 US fl oz = 29.5735295625 ml,
/// 1 cup = 8 fl oz).
/// </summary>
public static class UsUnits
{
    public const decimal GramsPerPound = 453.59237m;
    public const decimal GramsPerOunce = GramsPerPound / 16;
    public const decimal MillilitresPerFluidOunce = 29.5735295625m;
    public const decimal MillilitresPerCup = 8 * MillilitresPerFluidOunce;

    /// <summary>A US stick of butter is 4 oz, about 113 g.</summary>
    public const decimal GramsPerStickOfButter = 113m;

    /// <summary>
    /// Returns the amount and unit in metric, rounded the way <see cref="Scaling"/> rounds that unit.
    /// A cup of an ingredient with a grams-per-cup value (<paramref name="gramsPerCup"/>) becomes
    /// grams; any other cup becomes millilitres.
    /// </summary>
    public static (decimal Amount, Unit Unit) ToMetric(decimal amount, UsUnit unit, int? gramsPerCup) => unit switch
    {
        UsUnit.Cup when gramsPerCup is { } grams => (Scaling.Round(amount * grams, Unit.Gram), Unit.Gram),
        UsUnit.Cup => (Scaling.Round(amount * MillilitresPerCup, Unit.Millilitre), Unit.Millilitre),
        UsUnit.FluidOunce => (Scaling.Round(amount * MillilitresPerFluidOunce, Unit.Millilitre), Unit.Millilitre),
        UsUnit.Ounce => (Scaling.Round(amount * GramsPerOunce, Unit.Gram), Unit.Gram),
        UsUnit.Pound => (Scaling.Round(amount * GramsPerPound, Unit.Gram), Unit.Gram),
        UsUnit.StickOfButter => (Scaling.Round(amount * GramsPerStickOfButter, Unit.Gram), Unit.Gram),
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Not a US unit."),
    };
}
