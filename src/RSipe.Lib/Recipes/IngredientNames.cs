using RSipe.Lib.Text;

namespace RSipe.Lib.Recipes;

/// <summary>
/// Finds the ingredient a typed or imported text stands for: a name or plural in either language, or a short name that
/// only one ingredient has, ignoring case and accents. It also takes a line apart that names several ingredients
/// ("zout en peper"). The import, the recipe editor and the save use the same rules.
/// </summary>
public sealed class IngredientNames
{
    // Words at the end of a line that give the amount without a number. They go into the note.
    internal static readonly string[] AmountPhrases = ["to taste", "naar smaak", "as needed", "zo nodig"];

    // US names of baking ingredients that a US recipe measures in cups, with the English catalogue name they stand for.
    // Only names the catalogue's short names lack: "flour", "powdered sugar", "cornstarch" and the like come from there.
    // The normalizer keeps the apostrophe, so "confectioners' sugar" is a name of its own.
    private static readonly (string Alias, string Name)[] UsNames =
    [
        ("all-purpose flour", "plain flour"),
        ("all purpose flour", "plain flour"),
        ("confectioners' sugar", "icing sugar"),
        // "yogurt" is a short word of yoghurt and of Greek yoghurt, so the short words alone find neither.
        ("yogurt", "yoghurt"),
    ];

    private readonly Dictionary<string, IngredientName> _byName = new(StringComparer.Ordinal);

    // Every name, plural and short name, also one that several ingredients have.
    private readonly HashSet<string> _words = new(StringComparer.Ordinal);

    public IngredientNames(IReadOnlyList<IngredientName> catalogue)
    {
        foreach (var ingredient in catalogue)
        {
            foreach (var name in new[] { ingredient.NameNl, ingredient.PluralNl, ingredient.NameEn, ingredient.PluralEn })
            {
                var normalized = name is null ? "" : TextNormalizer.Normalize(name);
                if (normalized.Length > 0)
                {
                    _byName.TryAdd(normalized, ingredient);
                    _words.Add(normalized);
                }
            }
        }

        AddShortNames(catalogue);

        // A catalogue name always wins: an alias fills only a name that no ingredient has.
        foreach (var (alias, name) in UsNames)
        {
            if (_byName.TryGetValue(TextNormalizer.Normalize(name), out var ingredient))
            {
                _byName.TryAdd(TextNormalizer.Normalize(alias), ingredient);
            }
        }
    }

    // The short names ("flour" for plain flour) fill only names that no ingredient has, and only when one
    // ingredient owns the short name: "kaas" belongs to several, and a guess would be a silent wrong match.
    private void AddShortNames(IReadOnlyList<IngredientName> catalogue)
    {
        var owners = new Dictionary<string, List<IngredientName>>(StringComparer.Ordinal);
        foreach (var ingredient in catalogue)
        {
            foreach (var word in ingredient.ShortWords.Select(TextNormalizer.Normalize).Where(word => word.Length > 0).Distinct(StringComparer.Ordinal))
            {
                if (!owners.TryGetValue(word, out var list))
                {
                    owners[word] = list = [];
                }
                list.Add(ingredient);
            }
        }

        foreach (var (word, list) in owners)
        {
            _words.Add(word);
            if (list.Count == 1)
            {
                _byName.TryAdd(word, list[0]);
            }
        }
    }

    /// <summary>The ingredient with this name, or <see langword="null"/>.</summary>
    public IngredientName? Find(string name) => _byName.GetValueOrDefault(TextNormalizer.Normalize(name));

    /// <summary>
    /// As <see cref="Find(string)"/>, and "paprika" follows <see cref="PaprikaWord"/>: the vegetable or the spice.
    /// </summary>
    public IngredientName? Find(string name, Unit unit, bool counted, string? language)
    {
        var normalized = TextNormalizer.Normalize(name);
        return _byName.GetValueOrDefault(PaprikaWord.Lookup(normalized, unit, counted, language)) ?? _byName.GetValueOrDefault(normalized);
    }

    /// <summary>
    /// The parts of a text that names several known ingredients, joined by "en", "and", "&amp;", "+" or a comma, or empty
    /// when it does not. A whole name that the catalogue has is never taken apart, and neither is "of" or "or".
    /// </summary>
    public IReadOnlyList<string> Split(string text)
    {
        if (_words.Contains(TextNormalizer.Normalize(text)))
            return [];

        var parts = Parts(text, 0, Joints(text));
        return parts is { Count: > 1 } ? parts : [];
    }

    // The longest known name from start, and then the rest the same way; null when the text is not all known names.
    private List<string>? Parts(string text, int start, List<(int Start, int End)> joints)
    {
        for (var index = joints.Count; index >= 0; index--)
        {
            var (end, next) = index == joints.Count ? (text.Length, text.Length) : joints[index];
            if (end <= start)
                break;

            var part = text[start..end].Trim();
            if (Find(part) is null)
                continue;
            if (end == text.Length)
                return [part];
            if (Parts(text, next, joints) is { } rest)
                return [part, .. rest];
        }

        return null;
    }

    private static List<(int Start, int End)> Joints(string text)
    {
        var joints = new List<(int, int)>();
        var index = 0;
        while (index < text.Length)
        {
            var end = JointEnd(text, index);
            if (end > index)
            {
                joints.Add((index, end));
                index = end;
            }
            else
            {
                index++;
            }
        }

        return joints;
    }

    // Where the joining word or mark that starts at index ends; index when none starts there.
    private static int JointEnd(string text, int index)
    {
        if (text[index] == ' ')
            return WordEnd(text, index + 1) is var end && end > index + 1 ? end : index;

        if (text[index] is not (',' or '&' or '+'))
            return index;

        var after = index + 1;
        while (after < text.Length && text[after] == ' ')
        {
            after++;
        }

        // "salt, pepper, and nutmeg": the comma and the word are one joint.
        return text[index] == ',' ? WordEnd(text, after) : after;
    }

    // Where "en " or "and " at start ends; start when neither stands there.
    private static int WordEnd(string text, int start)
    {
        foreach (var word in (ReadOnlySpan<string>)["en ", "and "])
        {
            if (start + word.Length <= text.Length && string.Compare(text, start, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) == 0)
                return start + word.Length;
        }

        return start;
    }

    /// <summary>
    /// Takes words such as "naar smaak" or "to taste" off the end of a name: the name without them, and the words as
    /// written, or the name and "" when it does not end with such words or holds nothing else.
    /// </summary>
    public static (string Name, string Phrase) CutAmountPhrase(string name)
    {
        var text = name.TrimEnd(' ', '.', '!', ',', ';', ':');
        foreach (var phrase in AmountPhrases)
        {
            if (text.Length > phrase.Length && text.EndsWith(phrase, StringComparison.OrdinalIgnoreCase) && text[^(phrase.Length + 1)] is ' ' or ',')
            {
                var rest = text[..^phrase.Length].TrimEnd(' ', ',', ';', ':');
                if (rest.Length > 0)
                    return (rest, text[^phrase.Length..]);
            }
        }

        return (name, "");
    }
}
