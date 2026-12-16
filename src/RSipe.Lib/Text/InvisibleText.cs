using System.Globalization;
using System.Text;

namespace RSipe.Lib.Text;

/// <summary>
/// Takes the characters a member cannot see out of typed text, for the server and the editor. Copied web text carries
/// them, and some change the order text shows in.
/// </summary>
public static class InvisibleText
{
    // The joiner inside an emoji such as a cook (a person and a pan): without it the emoji falls apart.
    private const char EmojiJoiner = '\u200D';

    /// <summary>
    /// Returns <paramref name="text"/> without control characters, format characters (zero width, bidi, tag characters)
    /// and the line and paragraph separators. A line break stays, so a one-line field can still refuse it, and so does
    /// the emoji joiner. A tab becomes a space, so the words around it stay apart. Null stays null.
    /// </summary>
    public static string? Remove(string? text)
    {
        if (text is null)
            return null;

        var result = new StringBuilder(text.Length);
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            // A pair of surrogates is one character, such as a tag character.
            var width = char.IsSurrogatePair(text, index) ? 2 : 1;
            if (character == '\t')
            {
                result.Append(' ');
            }
            else if (character is '\n' or '\r' or EmojiJoiner || !IsInvisible(char.GetUnicodeCategory(text, index)))
            {
                result.Append(text, index, width);
            }

            index += width - 1;
        }

        return result.ToString();
    }

    /// <summary>
    /// Returns an optional one-line text as it is stored: without invisible characters, trimmed, or <see langword="null"/>
    /// when nothing is left.
    /// </summary>
    public static string? ToStored(string? text) => Remove(text)?.Trim() is { Length: > 0 } stored ? stored : null;

    private static bool IsInvisible(UnicodeCategory category) =>
        category is UnicodeCategory.Control or UnicodeCategory.Format
            or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
}
