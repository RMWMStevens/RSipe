using System.Globalization;

namespace RSipe.Lib.Text;

/// <summary>
/// What the classes that write plain text for the copy kept on the device share: the record and field
/// separators, and the reader of a whole number (docs/fast-start.md, rule 3).
/// </summary>
public static class StoredText
{
    /// <summary>The ASCII record separator, between the records of a stored text.</summary>
    public const char RecordSeparator = '\u001E';

    /// <summary>The ASCII unit separator, between the fields of a record.</summary>
    public const char FieldSeparator = '\u001F';

    /// <summary>Reads digits only, so no sign, no space and no separator passes. Returns false when it is not a number that fits.</summary>
    public static bool TryNumber(string text, out long value) =>
        long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);

    /// <summary>
    /// Reads a recipe's id: a server id, or the negative id of a recipe that is only on this device. Returns false for zero,
    /// and for a text with a plus sign or a space.
    /// </summary>
    public static bool TryRecipeId(string text, out int id) =>
        int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out id) && id != 0 && text[0] != '+';
}
