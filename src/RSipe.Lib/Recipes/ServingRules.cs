using System.Globalization;

namespace RSipe.Lib.Recipes;

/// <summary>
/// The servings a cook picks for a recipe, counted in the recipe's yield unit. A recipe in pieces counts
/// batches: the yield the author wrote is one batch, and the cook picks ½, 1, 2, 3 … batches. Other recipes
/// count whole servings.
/// </summary>
/// <remarks>
/// Servings stay a number of pieces, people or tins, so 2 batches of 25 pieces are 50 servings and ½ batch
/// is 12.5. The Lib types that keep servings hold a <see cref="decimal"/> for that.
/// </remarks>
public static class ServingRules
{
    /// <summary>The smallest number of batches: half a batch.</summary>
    private const decimal HalfBatch = 0.5m;

    /// <summary>The smallest servings: half a batch of a recipe of 1 piece.</summary>
    public const decimal MinServings = 0.5m;

    // A typed value below this goes to half a batch; from it up, to the nearest whole batch.
    private const decimal HalfBatchLimit = 0.75m;

    /// <summary>True when a recipe with this yield unit counts batches.</summary>
    public static bool InBatches(YieldUnit unit) => unit == YieldUnit.Pieces;

    /// <summary>The most batches of a recipe: the largest whole number whose pieces stay within <see cref="RecipeRules.YieldMax"/>, and at least 1.</summary>
    public static int MaxBatches(int recipeYield) => Math.Max(1, RecipeRules.YieldMax / recipeYield);

    /// <summary>The number of batches that <paramref name="servings"/> pieces make: 12.5 of a recipe of 25 is 0.5.</summary>
    public static decimal BatchesOf(decimal servings, int recipeYield) => servings / recipeYield;

    /// <summary>
    /// Returns the nearest servings the cook can pick. A recipe in batches goes to the nearest batch value:
    /// anything below 0.75 batch goes to ½, the rest to the nearest whole batch (a half goes up), and no more
    /// than <see cref="MaxBatches"/>. Other recipes go to the nearest whole number within the recipe limits.
    /// Fits a typed value and a value kept on the device before.
    /// </summary>
    public static decimal Fit(YieldUnit unit, int recipeYield, decimal servings)
    {
        if (!InBatches(unit))
            return Math.Clamp(Math.Round(servings, 0, MidpointRounding.AwayFromZero), RecipeRules.YieldMin, RecipeRules.YieldMax);

        var batches = BatchesOf(servings, recipeYield);
        var fitted = batches < HalfBatchLimit ? HalfBatch : Math.Round(batches, 0, MidpointRounding.AwayFromZero);
        return Math.Min(fitted, MaxBatches(recipeYield)) * recipeYield;
    }

    /// <summary>
    /// Returns the servings one step up (<paramref name="direction"/> above 0) or down. A recipe in batches
    /// goes ½, 1, 2, 3 …; the others by 1. The ends stay where they are.
    /// </summary>
    public static decimal Step(YieldUnit unit, int recipeYield, decimal servings, int direction)
    {
        var current = Fit(unit, recipeYield, servings);
        if (!InBatches(unit))
            return Fit(unit, recipeYield, current + Math.Sign(direction));

        var batches = BatchesOf(current, recipeYield);
        var next = direction > 0
            ? (batches < 1 ? 1 : batches + 1)
            : (batches <= 1 ? HalfBatch : batches - 1);
        return Fit(unit, recipeYield, next * recipeYield);
    }

    /// <summary>True when <see cref="Step"/> in this direction gives other servings.</summary>
    public static bool CanStep(YieldUnit unit, int recipeYield, decimal servings, int direction) =>
        Step(unit, recipeYield, servings, direction) != Fit(unit, recipeYield, servings);

    /// <summary>
    /// Reads typed batches as the servings they make, fitted: "½", "0,5", "0.5", "1½" and "2" all work, as in
    /// <see cref="AmountText.TryParse"/>. Returns <see langword="false"/> for anything else.
    /// </summary>
    public static bool TryParseBatches(string? text, int recipeYield, out decimal servings)
    {
        servings = 0;
        if (!AmountText.TryParse(text, out var batches))
            return false;

        // Capped first: a typed number of 28 digits would overflow the product.
        servings = Fit(YieldUnit.Pieces, recipeYield, Math.Min(batches, MaxBatches(recipeYield)) * recipeYield);
        return true;
    }

    /// <summary>
    /// The servings as the copy on the device keeps them: a whole number without a decimal part ("50"), a half with a full
    /// stop ("12.5"). An older release, which reads whole numbers only, skips a record with a half.
    /// </summary>
    public static string ToStoredText(decimal servings) => servings.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>
    /// Reads <see cref="ToStoredText"/> back. Returns <see langword="false"/> for anything else and for a
    /// value outside half a serving to <see cref="RecipeRules.YieldMax"/>; the value is not fitted to a recipe.
    /// </summary>
    public static bool TryParseStored(string text, out decimal servings) =>
        decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out servings)
        && IsStorable(servings);

    /// <summary>True for servings from half a serving up to <see cref="RecipeRules.YieldMax"/>.</summary>
    public static bool IsStorable(decimal servings) => servings is >= MinServings and <= RecipeRules.YieldMax;
}
