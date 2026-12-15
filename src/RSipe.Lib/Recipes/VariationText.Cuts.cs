namespace RSipe.Lib.Recipes;

// Finding what to cut: the range of each name with its article, and the list separator that goes with it.
public sealed partial class VariationText
{
    private static readonly string[] Articles = ["the", "a", "an", "de", "het", "een"];
    private static readonly string[] Joiners = ["and", "or", "en", "of"];

    // The ranges of the text to cut: each name with its article, and the separator that goes with it.
    private static List<(int Start, int End)> CutRanges(string text, IEnumerable<Hit> drops, IReadOnlyList<IngredientMention> mentions)
    {
        var ranges = drops.OrderBy(hit => hit.Start).Select(hit => (Start: ArticleStart(text, hit.Start), End: hit.End)).ToList();
        if (ranges.Count == 0)
            return ranges;

        // Where an ingredient name, with its article, starts and ends: a separator counts as part of a list next to one.
        var starts = mentions.Select(mention => ArticleStart(text, mention.Start)).ToHashSet();
        var ends = mentions.Select(mention => mention.End).ToHashSet();

        // Names with only a separator between them go together.
        var merged = new List<(int Start, int End)>();
        foreach (var range in ranges)
        {
            if (merged.Count > 0 && (range.Start <= merged[^1].End || OnlySeparators(text, merged[^1].End, range.Start)))
            {
                merged[^1] = (merged[^1].Start, Math.Max(merged[^1].End, range.End));
            }
            else
            {
                merged.Add(range);
            }
        }

        var extended = new List<(int Start, int End)>();
        foreach (var (start, end) in merged)
        {
            if (SeparatorBefore(text, start, ends) is { } before)
            {
                extended.Add((before, end));
            }
            else if (SeparatorAfter(text, end, starts) is { } after)
            {
                extended.Add((start, after));
            }
            else
            {
                extended.Add((start, end));
            }
        }

        var result = new List<(int Start, int End)>();
        foreach (var range in extended.OrderBy(range => range.Start))
        {
            if (result.Count > 0 && range.Start <= result[^1].End)
            {
                result[^1] = (result[^1].Start, Math.Max(result[^1].End, range.End));
            }
            else
            {
                result.Add(range);
            }
        }

        return result;
    }

    // The start of the article just before a name, or the name's own start when it has none.
    private static int ArticleStart(string text, int start)
    {
        var space = start;
        while (space > 0 && IsBlank(text[space - 1]))
        {
            space--;
        }
        if (space == start || space == 0)
            return start;

        var word = space;
        while (word > 0 && char.IsLetter(text[word - 1]))
        {
            word--;
        }
        return word < space && Articles.Any(article => text.AsSpan(word, space - word).Equals(article, StringComparison.OrdinalIgnoreCase)) ? word : start;
    }

    // A space or a tab: a line break ends a list.
    private static bool IsBlank(char character) => character is ' ' or '\t';

    // True when only spaces, commas and joiner words stand in text[from..to].
    private static bool OnlySeparators(string text, int from, int to)
    {
        if (to < from)
            return false;

        foreach (var token in text[from..to].Split([' ', '\t', ','], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!Joiners.Contains(token, StringComparer.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    // The start of the separator right before a name, when an ingredient name stands before that separator.
    private static int? SeparatorBefore(string text, int start, HashSet<int> mentionEnds)
    {
        var end = start;
        while (end > 0 && IsBlank(text[end - 1]))
        {
            end--;
        }
        if (end == 0)
            return null;

        int separatorStart;
        var viaJoiner = false;
        if (text[end - 1] == ',')
        {
            separatorStart = end - 1;
        }
        else
        {
            var word = end;
            while (word > 0 && char.IsLetter(text[word - 1]))
            {
                word--;
            }
            if (word == end || !Joiners.Any(joiner => text.AsSpan(word, end - word).Equals(joiner, StringComparison.OrdinalIgnoreCase)))
                return null;
            separatorStart = word;
            viaJoiner = true;
        }

        var before = separatorStart;
        while (before > 0 && IsBlank(text[before - 1]))
        {
            before--;
        }
        if (mentionEnds.Contains(before))
            return separatorStart;

        // A comma before the joiner ("the rice, the onion, and the lime") goes with it.
        if (!viaJoiner || before == 0 || text[before - 1] != ',')
            return null;

        var comma = before - 1;
        var beforeComma = comma;
        while (beforeComma > 0 && IsBlank(text[beforeComma - 1]))
        {
            beforeComma--;
        }
        return mentionEnds.Contains(beforeComma) ? comma : null;
    }

    // The end of the separator right after a name, when an ingredient name (with its article) follows it.
    private static int? SeparatorAfter(string text, int end, HashSet<int> mentionStarts)
    {
        var at = end;
        while (at < text.Length && IsBlank(text[at]))
        {
            at++;
        }
        if (at >= text.Length)
            return null;

        bool NameFollows(int from)
        {
            while (from < text.Length && IsBlank(text[from]))
            {
                from++;
            }
            return mentionStarts.Contains(from);
        }

        if (text[at] != ',')
            return JoinerEnd(text, at) is { } joinerEnd && NameFollows(joinerEnd) ? joinerEnd : null;

        // A joiner after the comma ("the rice, and the lime") goes with it.
        var commaEnd = at + 1;
        var afterComma = commaEnd;
        while (afterComma < text.Length && IsBlank(text[afterComma]))
        {
            afterComma++;
        }
        if (JoinerEnd(text, afterComma) is { } afterJoiner && NameFollows(afterJoiner))
            return afterJoiner;

        return NameFollows(commaEnd) ? commaEnd : null;
    }

    // The end of the joiner word that starts at text[at], or null when there is none.
    private static int? JoinerEnd(string text, int at)
    {
        var word = at;
        while (word < text.Length && char.IsLetter(text[word]))
        {
            word++;
        }
        return word > at && Joiners.Any(joiner => text.AsSpan(at, word - at).Equals(joiner, StringComparison.OrdinalIgnoreCase)) ? word : null;
    }
}
