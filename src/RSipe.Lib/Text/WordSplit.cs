using System.Globalization;
using System.Text;

namespace RSipe.Lib.Text;

/// <summary>
/// Splits text into words, for the recipe search (<see cref="Recipes.RecipeQuery"/>), the typo rule
/// (<see cref="Recipes.SearchWordCorrection"/>) and the check question of the form to join (<see cref="Accounts.KnowsName"/>).
/// </summary>
public static class WordSplit
{
    // A word starts at a letter or digit and goes on through letters, digits and combining marks (the
    // vowel signs of other scripts). It works on runes, so a letter outside the basic range is one letter.
    public static List<string> SplitWords(string text)
    {
        var words = new List<string>();
        var start = -1;
        var index = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.IsLetterOrDigit(rune) || (start >= 0 && IsMark(rune)))
            {
                if (start < 0)
                {
                    start = index;
                }
            }
            else if (start >= 0)
            {
                words.Add(text[start..index]);
                start = -1;
            }

            index += rune.Utf16SequenceLength;
        }

        if (start >= 0)
        {
            words.Add(text[start..]);
        }
        return words;
    }

    // The vowel signs and accents of a script. Not the variation selectors (U+FE00 to U+FE0F) that make a
    // letter or digit into an emoji, nor an enclosing mark such as the keycap: they end a word like any
    // other emoji part.
    private static bool IsMark(Rune rune) =>
        Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark
        && rune.Value is not (>= 0xFE00 and <= 0xFE0F);
}
