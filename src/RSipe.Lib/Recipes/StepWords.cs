using System.Text;
using RSipe.Lib.Text;

namespace RSipe.Lib.Recipes;

/// <summary>
/// One word to swap in a step: <see cref="From"/> as the ingredient had it, <see cref="To"/> as it reads now. <see cref="Language"/>
/// is the language of the name slot the word came from. When two swaps have the same <see cref="From"/>, a recipe in that
/// language takes its own swap first.
/// </summary>
public sealed record WordSwap(string From, string To, string? Language = null);

/// <summary>
/// Swaps the name of one ingredient in the text of a step, where the coverage check finds it: whole words, ignoring case and
/// accents, and the longest phrase first. The other ingredients of the recipe take their phrases first, so "red onion" keeps its
/// words when the swap is for "onion". A match that starts with a capital gives the new word a capital too.
/// </summary>
public static class StepWords
{
    private const string Key = "swap";

    /// <summary>
    /// Returns <paramref name="text"/> with each word of <paramref name="swaps"/> swapped for its new word, or the text itself when
    /// nothing matches. <paramref name="others"/> are the recipe's other ingredients.
    /// </summary>
    public static string Replace(string text, IReadOnlyList<WordSwap> swaps, IEnumerable<CoverageIngredient> others)
    {
        var swapped = swaps.Where(swap => TextNormalizer.Normalize(swap.From).Length > 0 && TextNormalizer.Normalize(swap.From) != TextNormalizer.Normalize(swap.To)).ToList();
        if (swapped.Count == 0)
            return text;

        var target = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var swap in swapped)
        {
            target.TryAdd(Phrase(swap.From), swap.To);
        }

        var mentions = IngredientMentions.Of(others.Append(new CoverageIngredient(Key, swapped.Select(swap => swap.From).ToList())));
        var found = mentions.Find(text).Where(mention => mention.Key == Key).OrderByDescending(mention => mention.Start).ToList();
        if (found.Count == 0)
            return text;

        var result = new StringBuilder(text);
        foreach (var mention in found)
        {
            var word = target[Phrase(text.Substring(mention.Start, mention.Length))];
            result.Remove(mention.Start, mention.Length);
            result.Insert(mention.Start, char.IsUpper(text[mention.Start]) ? Capital(word) : word);
        }

        return result.ToString();
    }

    private static string Phrase(string text) => string.Join(' ', IngredientMentions.Words(text).Select(word => word.Text));

    private static string Capital(string word) => word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..];
}
