namespace RSipe.Lib.Products;

/// <summary>
/// The barcode of a product box. A code is 8, 12 or 13 digits with a valid check digit; the app keeps
/// one form per product: the 13-digit form Open Food Facts uses, or the 8 digits of an EAN-8.
/// </summary>
public static class Barcode
{
    /// <summary>
    /// Returns <see langword="true"/> and the stored form for an EAN-13, an EAN-8, a UPC-A (the 13-digit form gets a leading 0)
    /// or a UPC-E (expanded to its UPC-A, then as a UPC-A). Spaces around the digits are ignored.
    /// </summary>
    public static bool TryNormalize(string? text, out string barcode)
    {
        barcode = "";
        var digits = text?.Trim() ?? "";
        if (digits.Length is not (8 or 12 or 13) || !digits.All(char.IsAsciiDigit))
            return false;

        if (digits.Length == 8)
            return TryEight(digits, out barcode);

        if (!HasValidCheckDigit(digits))
            return false;

        barcode = digits.Length == 12 ? "0" + digits : digits;
        return true;
    }

    // An EAN-8 first; else a UPC-E, which stands for a UPC-A.
    private static bool TryEight(string digits, out string barcode)
    {
        barcode = "";
        if (HasValidCheckDigit(digits))
        {
            barcode = digits;
            return true;
        }

        if (ExpandUpcE(digits) is { } upcA && HasValidCheckDigit(upcA))
        {
            barcode = "0" + upcA;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Returns the UPC-A (12 digits) that a UPC-E (8 digits: number system, six digits, check digit) stands for, or
    /// <see langword="null"/> when the number system is not 0 or 1.
    /// </summary>
    internal static string? ExpandUpcE(string upcE)
    {
        if (upcE[0] is not ('0' or '1'))
            return null;

        var middle = upcE.AsSpan(1, 6);
        var body = middle[5] switch
        {
            '0' or '1' or '2' => $"{middle[..2]}{middle[5]}0000{middle.Slice(2, 3)}",
            '3' => $"{middle[..3]}00000{middle.Slice(3, 2)}",
            '4' => $"{middle[..4]}00000{middle[4]}",
            _ => $"{middle[..5]}0000{middle[5]}",
        };
        return $"{upcE[0]}{body}{upcE[7]}";
    }

    /// <summary>
    /// Returns <see langword="true"/> when the last digit is the check digit of the others: from the right, the digits next to the
    /// check digit count three times, the next ones once, and the sum is a multiple of 10.
    /// </summary>
    internal static bool HasValidCheckDigit(string digits)
    {
        var sum = 0;
        for (var index = 0; index < digits.Length; index++)
        {
            var value = digits[digits.Length - 1 - index] - '0';
            sum += index % 2 == 0 ? value : value * 3;
        }

        return sum % 10 == 0;
    }
}
