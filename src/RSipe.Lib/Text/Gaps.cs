namespace RSipe.Lib.Text;

/// <summary>
/// A gap: three or more dots in a row, or the single ellipsis character. The AI reader writes it where
/// the source was hard to read, and the import keeps it. A draft may hold a gap; a published recipe may
/// not, and no catalogue ingredient takes one as its name (<see cref="Recipes.RecipeRules"/>).
/// </summary>
public static class Gaps
{
    /// <summary>The gap as the reader writes it.</summary>
    public const string Marker = "...";

    /// <summary>Whether the text holds a gap: a run of three or more dots, or the ellipsis character.</summary>
    public static bool HasGap(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        var dots = 0;
        foreach (var character in text)
        {
            if (character == '…')
                return true;

            dots = character == '.' ? dots + 1 : 0;
            if (dots == 3)
                return true;
        }

        return false;
    }
}
