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

    /// <summary>Returns the index of the first character at or after <paramref name="index"/> that is not a space.</summary>
    public static int SkipSpaces(string text, int index)
    {
        while (index < text.Length && text[index] == ' ')
            index++;
        return index;
    }
}
