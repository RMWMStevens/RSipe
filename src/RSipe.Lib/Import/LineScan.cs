namespace RSipe.Lib.Import;

/// <summary>What the line parsers of the import share: the bullets of a list and skipping spaces.</summary>
internal static class LineScan
{
    private static readonly string[] Bullets = ["-", "*", "•", "▢", "☐", "□", "▪", "●", "·"];

    /// <summary>
    /// Returns <paramref name="line"/> without its bullets and the spaces after them. A minus before a
    /// digit is a sign, not a bullet.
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
                if (text.StartsWith(bullet, StringComparison.Ordinal) && (bullet != "-" || text.Length > 1 && !char.IsAsciiDigit(text[1])))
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
