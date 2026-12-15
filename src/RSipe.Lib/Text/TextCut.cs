namespace RSipe.Lib.Text;

/// <summary>Cuts text to a length for a place that has little room, such as a link preview.</summary>
public static class TextCut
{
    /// <summary>
    /// Returns <paramref name="text"/> as it is when it has at most <paramref name="max"/> characters.
    /// Else returns the start of it without trailing spaces, then "…", in <paramref name="max"/>
    /// characters at most. It never splits a pair of surrogate chars (an emoji).
    /// </summary>
    public static string Shorten(string text, int max)
    {
        if (text.Length <= max)
            return text;

        var cut = max - 1;
        if (char.IsHighSurrogate(text[cut - 1]))
        {
            cut--;
        }

        return text[..cut].TrimEnd() + "…";
    }
}
