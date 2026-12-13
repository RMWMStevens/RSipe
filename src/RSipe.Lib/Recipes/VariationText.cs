using RSipe.Lib.Text;

namespace RSipe.Lib.Recipes;

/// <summary>
/// Rewrites the text of the base steps for one variation: the name of an ingredient the variation replaces
/// becomes the new name, and the name of one it leaves out is cut from the text.
/// </summary>
/// <remarks>
/// <para>
/// Names are found by <see cref="IngredientMentions"/>, the same as the coverage check and the amounts in
/// steps. A swap takes the name in the same form as the one in the step (the same language, singular or
/// plural), a leading capital stays, and the step's own words around it stay. Where the new ingredient lacks
/// that form, the same language comes first, then the other language. A short word (see
/// <see cref="CoverageIngredient.ShortNames"/>) is none of the four names, so it takes the name in the app's
/// language, in the singular.
/// </para>
/// <para>
/// A cut takes the article before the name (the, a, an, de, het, een) and one list separator next to it: a
/// comma or a joiner (and, or, en, of), only when another ingredient name stands on the other side of that
/// separator. A comma next to the joiner goes with it (", and the lime"), and a line break ends a list.
/// "the rice with the onion and the salt" without the onion is "the rice with the salt". A word
/// that a cut leaves at the start of a sentence or line gets a capital, a sentence that was only the name
/// goes with its punctuation, and a line with nothing left (such as a bullet) goes. A step with no letter or
/// digit left is omitted from the variation.
/// </para>
/// <para>
/// An ingredient that another line of the variation still has is left as written.
/// </para>
/// </remarks>
public sealed class VariationText
{
    private static readonly string[] Articles = ["the", "a", "an", "de", "het", "een"];
    private static readonly string[] Joiners = ["and", "or", "en", "of"];

    private readonly IngredientMentions? _matcher;
    private readonly Dictionary<string, Replacement> _replacements;
    private readonly string _language;

    private VariationText(IngredientMentions? matcher, Dictionary<string, Replacement> replacements, string language)
    {
        _matcher = matcher;
        _replacements = replacements;
        _language = language;
    }

    // The ingredient a change takes out of the text, and what takes its place (null for a cut).
    private sealed record Replacement(IngredientName Original, IngredientName? With);

    // A name found in a step that the variation changes: the characters it covers and what happens to it.
    private sealed record Hit(int Start, int End, Replacement Replacement);

    // A character of the new text, with the number of the swap it belongs to (-1 for the author's own).
    private readonly record struct Mark(char Character, int Swap);

    /// <summary>
    /// Returns what rewrites the base steps for the variation made of <paramref name="changes"/>.
    /// <paramref name="lines"/> are the ingredient lines of the variation: an ingredient that one of them
    /// still has stays in the text as it is.
    /// </summary>
    public static VariationText For(
        IReadOnlyList<RecipeIngredientLine> baseLines,
        IReadOnlyList<AppliedLine> lines,
        IReadOnlyList<RecipeVariationChange> changes,
        string language)
    {
        var present = lines.Select(line => CoverageIngredient.Of(line.Line.Ingredient).Key).ToHashSet(StringComparer.Ordinal);
        var replacements = new Dictionary<string, Replacement>(StringComparer.Ordinal);
        foreach (var change in changes)
        {
            if (change.Kind == VariationChangeKind.Add || change.FromLine is not { } from || from < 0 || from >= baseLines.Count)
                continue;

            var original = baseLines[from].Ingredient;
            var key = CoverageIngredient.Of(original).Key;
            if (present.Contains(key) || replacements.ContainsKey(key))
                continue;

            replacements[key] = new Replacement(original, change.Kind == VariationChangeKind.Replace ? change.To?.Ingredient : null);
        }

        // Every ingredient of the recipe takes part, so a longer name ("rode ui") keeps its words from a shorter one ("ui").
        var matcher = replacements.Count == 0
            ? null
            : IngredientMentions.Of(baseLines.Select(line => CoverageIngredient.Of(line.Ingredient)));
        return new VariationText(matcher, replacements, language);
    }

    /// <summary>Returns the step as the variation reads it, or <see langword="null"/> when nothing is left of it.</summary>
    public AppliedStep? Rewrite(RecipeStep step)
    {
        if (_matcher is null)
            return new AppliedStep(step, false, []);

        var text = step.Text ?? "";
        var mentions = _matcher.Find(text);
        var hits = new List<Hit>();
        foreach (var group in mentions.GroupBy(mention => mention.Start))
        {
            // Two ingredients that share a name can't be told apart: the text stays.
            var first = group.First();
            if (group.Count() == 1 && _replacements.TryGetValue(first.Key, out var replacement))
                hits.Add(new Hit(first.Start, first.End, replacement));
        }

        if (hits.Count == 0)
            return new AppliedStep(step, false, []);

        var cuts = CutRanges(text, hits.Where(hit => hit.Replacement.With is null), mentions);
        var swaps = hits.Where(hit => hit.Replacement.With is not null).OrderBy(hit => hit.Start).ToList();
        var marks = Build(text, cuts, swaps, out var gaps);
        gaps = DropLeftoverPunctuation(marks, gaps);
        CapitaliseSentenceStarts(marks, gaps);
        gaps = DropEmptyLines(marks, gaps);
        Tidy(marks, gaps);

        var result = string.Concat(marks.Select(mark => mark.Character));
        return result.Any(char.IsLetterOrDigit)
            ? new AppliedStep(new RecipeStep(result, step.DurationMinutes, step.IsPrep), false, SwapsOf(marks, text, swaps))
            : null;
    }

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
                merged[^1] = (merged[^1].Start, Math.Max(merged[^1].End, range.End));
            else
                merged.Add(range);
        }

        var extended = new List<(int Start, int End)>();
        foreach (var (start, end) in merged)
        {
            if (SeparatorBefore(text, start, ends) is { } before)
                extended.Add((before, end));
            else if (SeparatorAfter(text, end, starts) is { } after)
                extended.Add((start, after));
            else
                extended.Add((start, end));
        }

        var result = new List<(int Start, int End)>();
        foreach (var range in extended.OrderBy(range => range.Start))
        {
            if (result.Count > 0 && range.Start <= result[^1].End)
                result[^1] = (result[^1].Start, Math.Max(result[^1].End, range.End));
            else
                result.Add(range);
        }

        return result;
    }

    // The start of the article just before a name, or the name's own start when it has none.
    private static int ArticleStart(string text, int start)
    {
        var space = start;
        while (space > 0 && IsBlank(text[space - 1]))
            space--;
        if (space == start || space == 0)
            return start;

        var word = space;
        while (word > 0 && char.IsLetter(text[word - 1]))
            word--;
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
            end--;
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
                word--;
            if (word == end || !Joiners.Any(joiner => text.AsSpan(word, end - word).Equals(joiner, StringComparison.OrdinalIgnoreCase)))
                return null;
            separatorStart = word;
            viaJoiner = true;
        }

        var before = separatorStart;
        while (before > 0 && IsBlank(text[before - 1]))
            before--;
        if (mentionEnds.Contains(before))
            return separatorStart;

        // A comma before the joiner ("the rice, the onion, and the lime") goes with it.
        if (!viaJoiner || before == 0 || text[before - 1] != ',')
            return null;

        var comma = before - 1;
        var beforeComma = comma;
        while (beforeComma > 0 && IsBlank(text[beforeComma - 1]))
            beforeComma--;
        return mentionEnds.Contains(beforeComma) ? comma : null;
    }

    // The end of the separator right after a name, when an ingredient name (with its article) follows it.
    private static int? SeparatorAfter(string text, int end, HashSet<int> mentionStarts)
    {
        var at = end;
        while (at < text.Length && IsBlank(text[at]))
            at++;
        if (at >= text.Length)
            return null;

        bool NameFollows(int from)
        {
            while (from < text.Length && IsBlank(text[from]))
                from++;
            return mentionStarts.Contains(from);
        }

        if (text[at] != ',')
            return JoinerEnd(text, at) is { } joinerEnd && NameFollows(joinerEnd) ? joinerEnd : null;

        // A joiner after the comma ("the rice, and the lime") goes with it.
        var commaEnd = at + 1;
        var afterComma = commaEnd;
        while (afterComma < text.Length && IsBlank(text[afterComma]))
            afterComma++;
        if (JoinerEnd(text, afterComma) is { } afterJoiner && NameFollows(afterJoiner))
            return afterJoiner;

        return NameFollows(commaEnd) ? commaEnd : null;
    }

    // The end of the joiner word that starts at text[at], or null when there is none.
    private static int? JoinerEnd(string text, int at)
    {
        var word = at;
        while (word < text.Length && char.IsLetter(text[word]))
            word++;
        return word > at && Joiners.Any(joiner => text.AsSpan(at, word - at).Equals(joiner, StringComparison.OrdinalIgnoreCase)) ? word : null;
    }

    // The new text, character by character, and the places where something was cut out of it.
    private List<Mark> Build(string text, List<(int Start, int End)> cuts, List<Hit> swaps, out List<int> gaps)
    {
        var marks = new List<Mark>(text.Length);
        gaps = [];
        var cut = 0;
        var swap = 0;
        var index = 0;
        while (index < text.Length)
        {
            while (swap < swaps.Count && swaps[swap].Start < index)
                swap++;
            if (cut < cuts.Count && index == cuts[cut].Start)
            {
                gaps.Add(marks.Count);
                index = cuts[cut].End;
                cut++;
            }
            else if (swap < swaps.Count && index == swaps[swap].Start)
            {
                var hit = swaps[swap];
                foreach (var character in NameFor(text[hit.Start..hit.End], hit.Replacement))
                    marks.Add(new Mark(character, swap));
                index = hit.End;
                swap++;
            }
            else
            {
                marks.Add(new Mark(text[index], -1));
                index++;
            }
        }

        return marks;
    }

    // Closes the space a cut leaves: one space where two meet, none before the end or closing punctuation, and none around the text.
    private static void Tidy(List<Mark> marks, List<int> gaps)
    {
        for (var at = gaps.Count - 1; at >= 0; at--)
        {
            // Gaps can meet at the end of the text: a gap never points past it.
            var gap = Math.Min(gaps[at], marks.Count);
            var spaceLeft = gap > 0 && char.IsWhiteSpace(marks[gap - 1].Character);
            var spaceRight = gap < marks.Count && char.IsWhiteSpace(marks[gap].Character);
            if (spaceLeft && spaceRight)
            {
                // Keep a line break: the step shows its line breaks.
                marks.RemoveAt(IsLineBreak(marks[gap]) && !IsLineBreak(marks[gap - 1]) ? gap - 1 : gap);
            }
            else if (gap > 0 && IsBlank(marks[gap - 1].Character) && (gap == marks.Count || ".,;:!?)".Contains(marks[gap].Character)))
            {
                marks.RemoveAt(gap - 1);
            }
        }

        while (marks.Count > 0 && char.IsWhiteSpace(marks[^1].Character))
            marks.RemoveAt(marks.Count - 1);
        while (marks.Count > 0 && char.IsWhiteSpace(marks[0].Character))
            marks.RemoveAt(0);
    }

    private static bool IsLineBreak(Mark mark) => mark.Character is '\n' or '\r';

    // True when the gap is at the start of the step, of a line or of a sentence.
    private static bool StartsSentence(List<Mark> marks, int gap)
    {
        var left = gap - 1;
        while (left >= 0 && marks[left].Character is ' ' or '\t')
            left--;
        return left < 0 || marks[left].Character is '.' or '!' or '?' or '\n' or '\r';
    }

    // A sentence that was only the name leaves its punctuation: ". Add the rice." and ", then stir." lose it.
    // Returns the gaps in the new marks.
    private static List<int> DropLeftoverPunctuation(List<Mark> marks, List<int> gaps)
    {
        var result = new List<int>(gaps.Count);
        var shift = 0;
        var floor = 0;
        foreach (var original in gaps)
        {
            // A gap inside the punctuation just removed moves to where that removal began.
            var gap = Math.Max(original - shift, floor);
            result.Add(gap);
            if (!StartsSentence(marks, gap))
                continue;

            var next = gap;
            while (next < marks.Count && marks[next].Character is ' ' or '\t')
                next++;
            if (next >= marks.Count || !".!?,;:".Contains(marks[next].Character))
                continue;

            var end = next + 1;
            while (end < marks.Count && ".!?,;:".Contains(marks[end].Character))
                end++;
            while (end < marks.Count && marks[end].Character is ' ' or '\t')
                end++;
            marks.RemoveRange(next, end - next);
            shift += end - next;
            floor = next;
        }

        return result;
    }

    // A cut at the start of the step, of a sentence or of a line leaves a word that now starts it: it gets a capital.
    private static void CapitaliseSentenceStarts(List<Mark> marks, List<int> gaps)
    {
        foreach (var gap in gaps)
        {
            if (!StartsSentence(marks, gap))
                continue;

            var next = gap;
            while (next < marks.Count && marks[next].Character is ' ' or '\t')
                next++;
            if (next < marks.Count && char.IsLower(marks[next].Character))
                marks[next] = marks[next] with { Character = char.ToUpperInvariant(marks[next].Character) };
        }
    }

    // A line that a cut leaves with no letter or digit goes, with a line break next to it: "- the fish sauce" is a bullet with nothing after it.
    // Returns the gaps in the new marks.
    private static List<int> DropEmptyLines(List<Mark> marks, List<int> gaps)
    {
        var kept = new List<int>();
        var removedFrom = int.MaxValue;
        for (var at = gaps.Count - 1; at >= 0; at--)
        {
            var gap = gaps[at];
            if (gap >= removedFrom)
                continue;

            var start = gap;
            while (start > 0 && marks[start - 1].Character != '\n')
                start--;
            var end = gap;
            while (end < marks.Count && marks[end].Character != '\n')
                end++;

            var alone = start == 0 && end == marks.Count;
            if (alone || marks.Skip(start).Take(end - start).Any(mark => char.IsLetterOrDigit(mark.Character)))
            {
                kept.Insert(0, gap);
                continue;
            }

            // The line and the line break before it; the one after it for the first line. A line with an empty line on both sides takes one of them too.
            var from = start > 0 ? start - 1 : start;
            if (start >= 2 && marks[start - 2].Character == '\n' && end + 1 < marks.Count && marks[end + 1].Character == '\n')
                from = start - 2;
            var to = start > 0 ? end : end + 1;
            marks.RemoveRange(from, to - from);
            removedFrom = start;
            for (var index = 0; index < kept.Count; index++)
                kept[index] -= to - from;
        }

        return kept;
    }

    // Each swap as a place in the new text: the characters that belong to it stand side by side.
    private static List<StepSwap> SwapsOf(List<Mark> marks, string text, List<Hit> swaps)
    {
        var result = new List<StepSwap>();
        for (var number = 0; number < swaps.Count; number++)
        {
            var start = marks.FindIndex(mark => mark.Swap == number);
            if (start < 0)
                continue;

            var length = 0;
            while (start + length < marks.Count && marks[start + length].Swap == number)
                length++;
            result.Add(new StepSwap(start, length, text[swaps[number].Start..swaps[number].End]));
        }

        return result;
    }

    // The new ingredient's name in the form of the matched text: the same language and number, else the
    // same language, else the other. A leading capital of the matched text stays.
    private string NameFor(string matched, Replacement replacement)
    {
        var original = replacement.Original;
        var wanted = TextNormalizer.Normalize(matched);
        // The names in the order of the app's language, so a word that is the same in both ("tofu") reads as that language's.
        (string? Name, bool Dutch, bool Plural)[] slots = _language == "nl"
            ? [(original.NameNl, true, false), (original.PluralNl, true, true), (original.NameEn, false, false), (original.PluralEn, false, true)]
            : [(original.NameEn, false, false), (original.PluralEn, false, true), (original.NameNl, true, false), (original.PluralNl, true, true)];
        var slot = slots.FirstOrDefault(candidate => candidate.Name is not null && TextNormalizer.Normalize(candidate.Name) == wanted);
        var dutch = slot.Name is null ? _language == "nl" : slot.Dutch;
        var plural = slot.Name is not null && slot.Plural;

        var with = replacement.With!;
        string?[] choices = dutch
            ? plural ? [with.PluralNl, with.NameNl, with.PluralEn, with.NameEn] : [with.NameNl, with.NameEn, with.PluralNl, with.PluralEn]
            : plural ? [with.PluralEn, with.NameEn, with.PluralNl, with.NameNl] : [with.NameEn, with.NameNl, with.PluralEn, with.PluralNl];
        var name = choices.FirstOrDefault(choice => !string.IsNullOrWhiteSpace(choice)) ?? matched;
        return matched.Length > 0 && char.IsUpper(matched[0]) && name.Length > 0 && char.IsLower(name[0])
            ? char.ToUpperInvariant(name[0]) + name[1..]
            : name;
    }
}
