using System.Text;

namespace RSipe.Lib.Text;

/// <summary>
/// Turns a name into the form RSipe compares and stores for search: lower case, accents removed,
/// spaces trimmed and collapsed. "  Crème   Fraîche " becomes "creme fraiche". Combining accents and
/// invisible characters (a zero-width space, a soft hyphen) are dropped.
/// </summary>
/// <remarks>
/// It folds accents with a table of its own instead of Unicode normalization: the Blazor client has no
/// culture data (<c>InvariantGlobalization</c>), and the server and the client must give the same
/// result, because the server stores it in a unique column. The table covers the Latin letters of
/// Dutch, English and the languages recipes usually borrow from; other letters stay as they are.
/// </remarks>
public static class TextNormalizer
{
    private static readonly Dictionary<char, string> Folds = BuildFolds();

    public static string Normalize(string text) => Normalize(text, null);

    /// <summary>
    /// Same as <see cref="Normalize(string)"/>, and fills <paramref name="origins"/> with the index in
    /// <paramref name="text"/> of the character each normalized character came from: a fold such as "ß"
    /// to "ss" gives the same index twice, and a collapsed space gives the index of the first space.
    /// </summary>
    public static string Normalize(string text, List<int>? origins)
    {
        origins?.Clear();
        var result = new StringBuilder(text.Length);
        var pendingSpace = -1;
        for (var index = 0; index < text.Length; index++)
        {
            var original = text[index];
            if (IsIgnored(original))
                continue;

            if (char.IsWhiteSpace(original))
            {
                if (result.Length > 0 && pendingSpace < 0)
                {
                    pendingSpace = index;
                }
                continue;
            }

            if (pendingSpace >= 0)
            {
                result.Append(' ');
                origins?.Add(pendingSpace);
                pendingSpace = -1;
            }

            var lower = char.ToLowerInvariant(original);
            if (Folds.TryGetValue(lower, out var folded))
            {
                result.Append(folded);
                if (origins is not null)
                {
                    foreach (var _ in folded)
                    {
                        origins.Add(index);
                    }
                }
            }
            else
            {
                result.Append(lower);
                origins?.Add(index);
            }
        }

        return result.ToString();
    }

    /// <summary>
    /// Orders by the normalized name, so "Émile" sorts with the E names, then by id, so equal names have a fixed order.
    /// Runs in memory: <see cref="Normalize(string)"/> has no SQL translation.
    /// </summary>
    public static IOrderedEnumerable<T> OrderByName<T>(this IEnumerable<T> items, Func<T, string> name, Func<T, int> id) =>
        items.OrderBy(item => Normalize(name(item)), StringComparer.Ordinal).ThenBy(id);

    /// <summary>
    /// True for a character that has no place in a name: a combining accent (so "e" and U+0301 from a
    /// pasted or decomposed "é" give "e", as the precomposed letter does), a soft hyphen, a zero-width
    /// space and a byte order mark. Only the combining marks of the Latin accents (U+0300 to U+036F)
    /// count: the marks of other scripts are part of their letters.
    /// </summary>
    internal static bool IsIgnored(char character) =>
        character is >= '\u0300' and <= '\u036F' or '\u00AD' or '\u200B' or '\uFEFF';

    /// <summary>
    /// Returns <paramref name="text"/> with every control character (a line break, a tab, a separator)
    /// turned into a space, for text stored in a format that uses control characters as separators.
    /// Null gives an empty string.
    /// </summary>
    public static string ReplaceControls(string? text) =>
        text is null ? "" : string.Create(text.Length, text, (span, source) =>
        {
            for (var index = 0; index < source.Length; index++)
            {
                span[index] = char.IsControl(source[index]) ? ' ' : source[index];
            }
        });

    private static Dictionary<char, string> BuildFolds()
    {
        var folds = new Dictionary<char, string>();
        void Add(string letters, string plain)
        {
            foreach (var letter in letters)
            {
                folds[letter] = plain;
            }
        }

        Add("àáâãäåāăą", "a");
        Add("æ", "ae");
        Add("çćĉċč", "c");
        Add("ďđ", "d");
        Add("èéêëēĕėęě", "e");
        Add("ĝğġģ", "g");
        Add("ĥħ", "h");
        Add("ìíîïĩīĭįı", "i");
        Add("ĳ", "ij");
        Add("ĵ", "j");
        Add("ķ", "k");
        Add("ĺļľŀł", "l");
        Add("ñńņňŉ", "n");
        Add("òóôõöøōŏő", "o");
        Add("œ", "oe");
        Add("ŕŗř", "r");
        Add("śŝşš", "s");
        Add("ß", "ss");
        Add("ţťŧ", "t");
        Add("ùúûüũūŭůűų", "u");
        Add("ŵ", "w");
        Add("ýÿŷ", "y");
        Add("źżž", "z");
        return folds;
    }
}
