using System.Globalization;

namespace RSipe.Lib.Recipes;

/// <summary>Writes and reads ingredient amounts the way a cook writes them: "4½", "225", "0,05".</summary>
public static class AmountText
{
    private static readonly string[] Quarters = ["", "¼", "½", "¾"];

    /// <summary>
    /// Returns the amount in the culture's number format. Spoons, pinches, pieces and amounts without a
    /// unit show quarters as fractions (1.5 is "1½"); everything else shows at most 2 decimals, without
    /// trailing zeros.
    /// </summary>
    public static string Format(decimal amount, Unit unit, CultureInfo culture)
    {
        if (ShowsFractions(unit) && amount >= 0 && decimal.Truncate(amount * 4) == amount * 4)
        {
            var whole = decimal.Truncate(amount);
            var quarter = (int)((amount - whole) * 4);
            return whole == 0 && quarter > 0
                ? Quarters[quarter]
                : whole.ToString("0", culture) + Quarters[quarter];
        }

        return Math.Round(amount, 2, MidpointRounding.AwayFromZero).ToString("0.##", culture);
    }

    /// <summary>
    /// Reads an amount as typed: "1,5", "1.5", "½", "1½", "1 1/2" or "3/4". A comma and a point both
    /// count as the decimal separator, so a Dutch and an English keyboard both work. Returns
    /// <see langword="false"/> for anything else, also for empty text.
    /// </summary>
    public static bool TryParse(string? text, out decimal amount)
    {
        amount = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var spaced = text.Trim().Replace("¼", " 1/4", StringComparison.Ordinal)
            .Replace("½", " 1/2", StringComparison.Ordinal)
            .Replace("¾", " 3/4", StringComparison.Ordinal);
        var parts = spaced.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        switch (parts.Length)
        {
            case 1:
                return TryParseFraction(parts[0], out amount) || TryParseNumber(parts[0], out amount);
            case 2:
                if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var whole)
                    || !TryParseFraction(parts[1], out var fraction))
                {
                    return false;
                }

                amount = whole + fraction;
                return true;
            default:
                return false;
        }
    }

    private static bool ShowsFractions(Unit unit) =>
        unit is Unit.Tablespoon or Unit.Teaspoon or Unit.Pinch or Unit.Piece or Unit.None;

    private static bool TryParseNumber(string text, out decimal amount) =>
        decimal.TryParse(text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount);

    private static bool TryParseFraction(string text, out decimal amount)
    {
        amount = 0;
        var slash = text.IndexOf('/', StringComparison.Ordinal);
        if (slash <= 0
            || !int.TryParse(text.AsSpan(0, slash), NumberStyles.None, CultureInfo.InvariantCulture, out var numerator)
            || !int.TryParse(text.AsSpan(slash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var denominator)
            || denominator == 0)
        {
            return false;
        }

        amount = Math.Round((decimal)numerator / denominator, 4, MidpointRounding.AwayFromZero);
        return true;
    }
}
