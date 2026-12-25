using RSipe.Lib.Text;

namespace RSipe.Lib.Recipes;

// Building and tidying the new text: one mark per character, the places where something was cut, and the swapped names.
public sealed partial class VariationText
{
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
            {
                swap++;
            }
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
                {
                    marks.Add(new Mark(character, swap));
                }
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
        {
            marks.RemoveAt(marks.Count - 1);
        }
        while (marks.Count > 0 && char.IsWhiteSpace(marks[0].Character))
        {
            marks.RemoveAt(0);
        }
    }

    private static bool IsLineBreak(Mark mark) => mark.Character is '\n' or '\r';

    // True when the gap is at the start of the step, of a line or of a sentence.
    private static bool StartsSentence(List<Mark> marks, int gap)
    {
        var left = gap - 1;
        while (left >= 0 && marks[left].Character is ' ' or '\t')
        {
            left--;
        }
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
            {
                next++;
            }
            if (next >= marks.Count || !".!?,;:".Contains(marks[next].Character))
                continue;

            var end = next + 1;
            while (end < marks.Count && ".!?,;:".Contains(marks[end].Character))
            {
                end++;
            }
            while (end < marks.Count && marks[end].Character is ' ' or '\t')
            {
                end++;
            }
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
            {
                next++;
            }
            if (next < marks.Count && char.IsLower(marks[next].Character))
            {
                marks[next] = marks[next] with { Character = char.ToUpperInvariant(marks[next].Character) };
            }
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
            {
                start--;
            }
            var end = gap;
            while (end < marks.Count && marks[end].Character != '\n')
            {
                end++;
            }

            var alone = start == 0 && end == marks.Count;
            if (alone || marks.Skip(start).Take(end - start).Any(mark => char.IsLetterOrDigit(mark.Character)))
            {
                kept.Insert(0, gap);
                continue;
            }

            // The line and the line break before it; the one after it for the first line. A line with an empty line on both sides takes one of them too.
            var from = start > 0 ? start - 1 : start;
            if (start >= 2 && marks[start - 2].Character == '\n' && end + 1 < marks.Count && marks[end + 1].Character == '\n')
            {
                from = start - 2;
            }
            var to = start > 0 ? end : end + 1;
            marks.RemoveRange(from, to - from);
            removedFrom = start;
            for (var index = 0; index < kept.Count; index++)
            {
                kept[index] -= to - from;
            }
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
            {
                length++;
            }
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
        // The names in the order of the text's language, so a word that is the same in both ("tofu") reads as that language's.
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
