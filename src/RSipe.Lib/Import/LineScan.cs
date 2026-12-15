namespace RSipe.Lib.Import;

/// <summary>What the line parsers of the import share: the bullets of a list and skipping spaces.</summary>
internal static class LineScan
{
    private static readonly string[] Bullets = ["-", "–", "—", "*", "•", "▢", "☐", "☑", "☒", "□", "▪", "●", "·"];

    /// <summary>The fraction glyphs a line may start an amount with, with their text.</summary>
    public static readonly (char Glyph, string Text)[] Fractions =
    [
        ('¼', "1/4"), ('½', "1/2"), ('¾', "3/4"), ('⅓', "1/3"), ('⅔', "2/3"),
        ('⅛', "1/8"), ('⅜', "3/8"), ('⅝', "5/8"), ('⅞', "7/8"),
    ];

    /// <summary>
    /// Returns <paramref name="line"/> without its bullets and the spaces after them. A "-" counts as a
    /// bullet also right before a digit: "-200 g bloem" is a list item, and an amount is never negative.
    /// </summary>
    public static string StripBullets(string line)
    {
        var text = line.Trim();
        var stripped = true;
        while (stripped)
        {
            stripped = false;
            foreach (var bullet in Bullets)
            {
                if (text.StartsWith(bullet, StringComparison.Ordinal))
                {
                    text = text[bullet.Length..].TrimStart();
                    stripped = true;
                }
            }
        }

        return text;
    }

    /// <summary>
    /// The words that join two amounts as a range ("2 to 3 cups", "4 tot 6 personen", "2 a 3"). A unit word or a
    /// name never starts with one followed by a number, so a range can only be read where a number comes before.
    /// </summary>
    public static readonly string[] AmountRangeWords = ["to", "tot", "or", "of", "à", "á", "a"];

    /// <summary>Returns <see langword="true"/> for a hyphen, an en dash or an em dash.</summary>
    public static bool IsDash(char character) => character is '-' or '–' or '—';

    /// <summary>Returns <see langword="true"/> for a word that is one dash.</summary>
    public static bool IsDash(string word) => word is "-" or "–" or "—";

    /// <summary>Returns the index of the first character at or after <paramref name="index"/> that is not a space.</summary>
    public static int SkipSpaces(string text, int index)
    {
        while (index < text.Length && text[index] == ' ')
        {
            index++;
        }
        return index;
    }
}
