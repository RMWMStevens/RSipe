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
/// <see cref="CoverageIngredient.ShortNames"/>) is none of the four names, so it takes the name in the text's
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
/// <para>
/// The class is in three files, by phase: this one (the rewrite), <c>VariationText.Cuts.cs</c> (finding what to
/// cut) and <c>VariationText.Marks.cs</c> (building and tidying the new text).
/// </para>
/// </remarks>
public sealed partial class VariationText
{
    private readonly IngredientMentions? _matcher;
    private readonly Dictionary<string, Replacement> _replacements;
    // The language of the step texts, not of the app.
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
            {
                hits.Add(new Hit(first.Start, first.End, replacement));
            }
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
}
