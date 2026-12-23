using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.Lib.Translation;

/// <summary>The kind of a translatable text, which sets its rules, its limit and its place on the correction page.</summary>
public enum CorrectionTextKind
{
    Name,
    Description,
    Step,
    Section,
    Note,
    VariationName,
}

/// <summary>One stored translation row as the correction page reads it.</summary>
/// <param name="MachineText">The machine's text, kept when a member corrected the row; null while nobody did.</param>
/// <param name="CorrectedBy">The name of the member who corrected the row last, or null for a member who left; null with <see cref="MachineText"/> null means no correction.</param>
public sealed record CorrectionRow(string Key, string Hash, string Text, string? MachineText, string? CorrectedBy);

/// <summary>One field of the correction page: one original text of one owner, with the translation that shows now.</summary>
public sealed record CorrectionField(string Hash, string Key, string Original, string Translation, string? MachineText, string? CorrectedBy);

/// <summary>
/// The rules and the grouping of a member's correction of a machine translation. A correction follows the rules of typed text,
/// with the limit of its field doubled, because a translation can be longer than its original. The same original text in more
/// than one place of an owner is one field: a save changes all its places.
/// </summary>
public static class CorrectionTexts
{
    /// <summary>Returns the kind of the text <paramref name="key"/> of the owner <paramref name="owner"/> (<c>recipe</c>, <c>v:0</c> or <c>c:12</c>).</summary>
    public static CorrectionTextKind KindOf(string owner, string key)
    {
        var text = WithoutPrefix(owner, key);
        if (text == "name")
            return owner == "recipe" ? CorrectionTextKind.Name : CorrectionTextKind.VariationName;
        if (text == "description")
            return CorrectionTextKind.Description;
        if (text.Contains("step:", StringComparison.Ordinal))
            return CorrectionTextKind.Step;
        return text.EndsWith(":section", StringComparison.Ordinal) ? CorrectionTextKind.Section : CorrectionTextKind.Note;
    }

    /// <summary>Returns the longest a correction of this kind may be: twice the field's own limit.</summary>
    public static int LimitOf(CorrectionTextKind kind) => kind switch
    {
        CorrectionTextKind.Name => 2 * RecipeRules.NameMax,
        CorrectionTextKind.Description => 2 * RecipeRules.DescriptionMax,
        CorrectionTextKind.Step => 2 * RecipeRules.StepTextMax,
        CorrectionTextKind.Section => 2 * RecipeRules.SectionMax,
        CorrectionTextKind.Note => 2 * RecipeRules.NoteMax,
        CorrectionTextKind.VariationName => 2 * RecipeRules.VariationNameMax,
        _ => 0,
    };

    /// <summary>Only a description and a step may hold a line break, as in the editor.</summary>
    public static bool AllowsLineBreaks(CorrectionTextKind kind) => kind is CorrectionTextKind.Description or CorrectionTextKind.Step;

    /// <summary>Returns the rules a correction of this kind breaks. Invisible characters are removed first, as typed text is cleaned.</summary>
    public static IReadOnlyList<RecipeRule> RulesBroken(CorrectionTextKind kind, string? text)
    {
        var rules = new List<RecipeRule>();
        var clean = InvisibleText.Remove(text) ?? "";
        if (clean.Trim().Length == 0)
        {
            rules.Add(RecipeRule.Required);
        }
        if (clean.Length > LimitOf(kind))
        {
            rules.Add(RecipeRule.TooLong);
        }
        if (ContactDetails.Find(clean) is { } found)
        {
            rules.Add(found.Kind switch
            {
                ContactKind.Email => RecipeRule.EmailInText,
                ContactKind.Phone => RecipeRule.PhoneInText,
                _ => RecipeRule.LinkInText,
            });
        }
        if (!AllowsLineBreaks(kind) && clean.Any(char.IsControl))
        {
            rules.Add(RecipeRule.ControlCharacters);
        }
        return rules;
    }

    /// <summary>
    /// Returns the text as it is stored, as typed text is: no invisible characters, nothing blank at an end, and no line break
    /// outside a description and a step.
    /// </summary>
    public static string Stored(CorrectionTextKind kind, string? text)
    {
        var clean = InvisibleText.Remove(text) ?? "";
        return (AllowsLineBreaks(kind) ? clean : TextNormalizer.ReplaceControls(clean)).Trim();
    }

    /// <summary>
    /// Returns the fields of one owner: its rows whose original still has their fingerprint, grouped by that fingerprint, so the
    /// same original text in more than one place is one field. The first row by key gives the field's key, translation and credit,
    /// and the fields show in the order the recipe reads.
    /// </summary>
    public static List<CorrectionField> FieldsOf(string owner, IReadOnlyDictionary<string, string> texts, IEnumerable<CorrectionRow> rows) =>
        [.. rows
            .Where(row => texts.TryGetValue(row.Key, out var original) && TextHash.Of(original) == row.Hash)
            .GroupBy(row => row.Hash, StringComparer.Ordinal)
            .Select(group => group.OrderBy(row => row.Key, StringComparer.Ordinal).First())
            .OrderBy(first => OrderOf(owner, first.Key))
            .Select(first => new CorrectionField(first.Hash, first.Key, texts[first.Key], first.Text, first.MachineText, first.CorrectedBy))];

    // The key without its owner's prefix: an author's variation has <c>v:0:</c> before its keys, the recipe and a contributed
    // variation have none.
    private static string WithoutPrefix(string owner, string key) =>
        owner.StartsWith("v:", StringComparison.Ordinal) && key.StartsWith(owner + ":", StringComparison.Ordinal)
            ? key[(owner.Length + 1)..]
            : key;

    // The order the fields show in, as the recipe reads: name, description, the lines, the steps; a variation: name, changes, steps.
    private static (int Rank, int A, int B) OrderOf(string owner, string key)
    {
        var text = WithoutPrefix(owner, key);
        if (text == "name")
            return (0, 0, 0);
        if (text == "description")
            return (1, 0, 0);
        if (text.StartsWith("line:", StringComparison.Ordinal))
        {
            var rest = text.AsSpan(5);
            return (2, int.Parse(rest[..rest.IndexOf(':')]), text.EndsWith(":note", StringComparison.Ordinal) ? 1 : 0);
        }
        if (text.StartsWith("change:", StringComparison.Ordinal))
        {
            var rest = text.AsSpan(7);
            return (1, int.Parse(rest[..rest.IndexOf(':')]), text.EndsWith(":note", StringComparison.Ordinal) ? 1 : 0);
        }
        return (owner == "recipe" ? 3 : 2, int.Parse(text.AsSpan(5)), 0);
    }
}
