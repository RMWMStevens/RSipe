using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using RSipe.Lib.Translation;

namespace RSipe.App.Translations;

/// <summary>The kind of a flag of the translation check.</summary>
public enum TranslationFlagKind
{
    Script,
    Word,
    Number,
    Unit,
}

/// <param name="Kind">The kind of the flag; the log counts kinds only.</param>
/// <param name="Word">The flagged word, letter or change. It goes to the provider in a fix call and never to the log, because it is recipe text.</param>
public sealed record TranslationFlag(TranslationFlagKind Kind, string Word);

/// <summary>The program check of a translated text against its source.</summary>
public interface ITranslationCheck
{
    /// <summary>Returns the flags of <paramref name="translation"/> against <paramref name="source"/>; empty when the text passes.</summary>
    IReadOnlyList<TranslationFlag> Flags(string source, string translation, TextLanguage target, TranslationRequest request);
}

/// <summary>
/// Checks four things: letters outside the Latin script, the numbers, the unit words with their number, and words that are not
/// in the target language's list. A word of the source text does not pass; the request's glossary does, and for a Dutch target
/// its names.
/// </summary>
public sealed class TranslationCheck : ITranslationCheck
{
    private static readonly Regex WordRegex = new(@"[\p{L}\p{M}]+(?:['’][\p{L}\p{M}]+)*", RegexOptions.Compiled);

    private static readonly Regex NumberRegex = new(
        @"(\d+)\s*([½¼¾⅓⅔⅛⅜⅝⅞])|(\d+)\s+(\d+)/(\d+)|(\d+(?:[.,]\d+)?)(?:/(\d+))?|([½¼¾⅓⅔⅛⅜⅝⅞])",
        RegexOptions.Compiled);

    // A separator before exactly three digits splits thousands (1,000 or 1.000), not decimals.
    private static readonly Regex Thousands = new(@"^[1-9]\d{0,2}(?:[.,]\d{3})+$", RegexOptions.Compiled);

    private static readonly Dictionary<string, double> Fractions = new()
    {
        ["½"] = 0.5,
        ["¼"] = 0.25,
        ["¾"] = 0.75,
        ["⅓"] = 1.0 / 3.0,
        ["⅔"] = 2.0 / 3.0,
        ["⅛"] = 0.125,
        ["⅜"] = 0.375,
        ["⅝"] = 0.625,
        ["⅞"] = 0.875,
    };

    // The amount before a Dutch weight: a number as NumberRegex reads it, or a Dutch amount word.
    private const string WeightAmount =
        @"\d+\s*[½¼¾⅓⅔⅛⅜⅝⅞]|\d+\s+\d+/\d+|\d+(?:[.,]\d+)?(?:/\d+)?|[½¼¾⅓⅔⅛⅜⅝⅞]|(?:(?:een|één)\s+)?(?:half|halve|driekwart|kwart)|" +
        @"anderhalve|anderhalf|één|een|twee|drie|vier|vijf|zes|zeven|acht|negen|tien|per";

    // A Dutch weight with its amount or range: "2 ons", "een half pond", "2 à 3 ons". "bij ons" (us) has no amount before it, and
    // "onsen" before an egg word is the Japanese egg.
    private static readonly Regex DutchWeight = new(
        @"(?<![\p{L}\d])(?:(?<first>" + WeightAmount + @")(?<between>\s*(?:-|–|à|tot|of)\s*))?(?<amount>" + WeightAmount + @")\s*-?\s*" +
        @"(?<unit>ponden|pond|onsen|ons)(?!\p{L}|-\p{L}|\s+(?:ei|eieren|eitjes?|tamago)(?!\p{L}))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Dictionary<string, double> AmountWords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["per"] = 1,
        ["een"] = 1,
        ["één"] = 1,
        ["half"] = 0.5,
        ["halve"] = 0.5,
        ["kwart"] = 0.25,
        ["driekwart"] = 0.75,
        ["anderhalf"] = 1.5,
        ["anderhalve"] = 1.5,
        ["twee"] = 2,
        ["drie"] = 3,
        ["vier"] = 4,
        ["vijf"] = 5,
        ["zes"] = 6,
        ["zeven"] = 7,
        ["acht"] = 8,
        ["negen"] = 9,
        ["tien"] = 10,
    };

    // An English pound or ounce, but not the "pound" of a pound cake.
    private static readonly Regex EnglishWeight = new(
        @"(?<!\p{L})(?:pounds?|lbs?|ounces?|oz)(?!\p{L}|[\s-]?cakes?(?!\p{L}))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    // The "pound" of a pound cake, which is a name. After a number it is a weight ("1 pound cake flour").
    private static readonly Regex PoundCake = new(
        @"(?<![\d½¼¾⅓⅔⅛⅜⅝⅞]\s*-?\s*)(?<!\p{L})pound[\s-]?(?=cakes?(?!\p{L}))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    // Unit word (lower case) to measure; the same measure on both sides is a match. el = tbsp, tl = tsp, kopje = cup, and back.
    private static readonly IReadOnlyDictionary<string, string> Units = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["el"] = "tbsp",
        ["eetlepel"] = "tbsp",
        ["eetlepels"] = "tbsp",
        ["tbsp"] = "tbsp",
        ["tbs"] = "tbsp",
        ["tablespoon"] = "tbsp",
        ["tablespoons"] = "tbsp",
        ["tl"] = "tsp",
        ["theelepel"] = "tsp",
        ["theelepels"] = "tsp",
        ["tsp"] = "tsp",
        ["teaspoon"] = "tsp",
        ["teaspoons"] = "tsp",
        ["kop"] = "cup",
        ["kopje"] = "cup",
        ["kopjes"] = "cup",
        ["koppen"] = "cup",
        ["cup"] = "cup",
        ["cups"] = "cup",
        ["g"] = "g",
        ["gr"] = "g",
        ["gram"] = "g",
        ["grams"] = "g",
        ["gramme"] = "g",
        ["grammes"] = "g",
        ["grammen"] = "g",
        ["kg"] = "kg",
        ["kilo"] = "kg",
        ["kilos"] = "kg",
        ["kilogram"] = "kg",
        ["kilograms"] = "kg",
        ["kilogrammen"] = "kg",
        ["l"] = "l",
        ["liter"] = "l",
        ["liters"] = "l",
        ["litre"] = "l",
        ["litres"] = "l",
        ["ml"] = "ml",
        ["milliliter"] = "ml",
        ["millilitre"] = "ml",
        ["millilitres"] = "ml",
        ["milliliters"] = "ml",
        ["dl"] = "dl",
        ["deciliter"] = "dl",
        ["deciliters"] = "dl",
        ["decilitre"] = "dl",
        ["decilitres"] = "dl",
        ["cl"] = "cl",
        ["centiliter"] = "cl",
        ["centiliters"] = "cl",
        ["centilitre"] = "cl",
        ["centilitres"] = "cl",
        ["cm"] = "cm",
        ["centimeter"] = "cm",
        ["centimetre"] = "cm",
        ["centimetres"] = "cm",
        ["centimeters"] = "cm",
        ["mm"] = "mm",
        ["millimeter"] = "mm",
        ["millimeters"] = "mm",
        ["millimetre"] = "mm",
        ["millimetres"] = "mm",
        ["graden"] = "deg",
        ["degrees"] = "deg",
        ["degree"] = "deg",
        ["°c"] = "deg",
        ["°"] = "deg",
        ["°f"] = "F",
        ["fahrenheit"] = "F",
        ["graden fahrenheit"] = "F",
        ["degrees fahrenheit"] = "F",
        ["graden f"] = "F",
        ["degrees f"] = "F",
        ["inch"] = "inch",
        ["inches"] = "inch",
        ["duim"] = "inch",
        ["quart"] = "quart",
        ["quarts"] = "quart",
        ["oz"] = "oz",
        ["ounce"] = "oz",
        ["ounces"] = "oz",
        ["ons"] = "ons",
        ["lb"] = "lb",
        ["lbs"] = "lb",
        ["pound"] = "lb",
        ["pounds"] = "lb",
        ["pond"] = "pond",
        ["ponden"] = "pond",
        ["pint"] = "pint",
        ["pints"] = "pint",
        ["pinten"] = "pint",
    };

    // \G keeps the match right after the number: Match(text, start) alone also finds a unit further on.
    private static readonly Regex UnitAfter = new(
        @"\G\s*-?\s*(" + string.Join("|", Units.Keys.OrderByDescending(key => key.Length).Select(Regex.Escape)) + @")(?![^\W\d_])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    // Unit words that must come back as the target language's word; a text that keeps the source language's word is flagged.
    // The others stay as they are (g, ml, kg, inch, quart), so they are not flagged.
    private static readonly HashSet<string> LeftInDutchTarget = new(StringComparer.Ordinal)
    {
        "tbsp", "tbs", "tablespoon", "tablespoons", "tsp", "teaspoon", "teaspoons", "cup", "cups", "pound", "pounds", "ounce", "ounces",
    };

    private static readonly HashSet<string> LeftInEnglishTarget = new(StringComparer.Ordinal)
    {
        "el", "eetlepel", "eetlepels", "tl", "theelepel", "theelepels", "kop", "kopje", "kopjes", "koppen", "graden", "duim",
    };

    // Quart, lb and oz (also "fl oz") stay in a Dutch text. They are not in the Dutch list, so they stay out of the word check.
    private static readonly HashSet<string> StayInDutchTarget = new(StringComparer.Ordinal) { "quart", "quarts", "lb", "lbs", "oz", "fl" };

    /// <inheritdoc />
    public IReadOnlyList<TranslationFlag> Flags(string source, string translation, TextLanguage target, TranslationRequest request)
    {
        var allowed = AllowedWords(request, target);
        return target == TextLanguage.Dutch
            ? FlagsDutch(source, translation, WordLists.Dutch, allowed)
            : FlagsEnglish(source, translation, WordLists.English, allowed);
    }

    // The words of the request that pass in the target language: the allow list, the glossary's words both ways for a Dutch
    // target and its English words only for an English target, and the names for a Dutch target.
    private static HashSet<string> AllowedWords(TranslationRequest request, TextLanguage target)
    {
        var allowed = new HashSet<string>(StringComparer.Ordinal);
        allowed.UnionWith(target == TextLanguage.Dutch ? WordLists.DutchAllow : WordLists.EnglishAllow);
        foreach (var entry in request.Glossary)
        {
            if (target == TextLanguage.Dutch)
            {
                allowed.UnionWith(Words(entry.Dutch));
            }

            allowed.UnionWith(Words(entry.English));
        }

        if (target == TextLanguage.Dutch)
        {
            foreach (var name in request.Names)
            {
                allowed.UnionWith(Words(name.Name));
            }
        }

        return allowed;
    }

    internal static List<TranslationFlag> FlagsDutch(string source, string translation, IReadOnlySet<string> list, IReadOnlySet<string> allowed)
    {
        var flags = Flags(source, PoundCake.Replace(translation, ""), LeftInDutchTarget,
            word => StayInDutchTarget.Contains(word) || IsDutchWord(word, list, allowed));

        // A pound is lb and an ounce oz, never a pond or ons. The number check misses "half a pound" as "een half pond".
        if (EnglishWeight.IsMatch(source))
        {
            flags.AddRange(DutchWeight.Matches(translation)
                .Select(match => match.Groups["unit"].Value.ToLowerInvariant())
                .Distinct()
                .Select(unit => new TranslationFlag(TranslationFlagKind.Unit, unit)));
        }

        return flags;
    }

    // A Dutch pond and ons come back in grams, so the numbers and units are checked against the source in grams.
    internal static List<TranslationFlag> FlagsEnglish(string source, string translation, IReadOnlySet<string> list, IReadOnlySet<string> allowed) =>
        Flags(InGrams(source), translation, LeftInEnglishTarget, word => allowed.Contains(word) || IsEnglishWord(word, list));

    // The text with each pond (500 g) and ons (100 g) in grams: "een half pond" is "250 g", "2 à 3 ons" is "200 à 300 g".
    private static string InGrams(string dutch) => DutchWeight.Replace(dutch, match =>
    {
        var perUnit = match.Groups["unit"].Value.StartsWith("pond", StringComparison.OrdinalIgnoreCase) ? 500 : 100;
        var first = match.Groups["first"].Success ? Grams(match.Groups["first"].Value, perUnit) + match.Groups["between"].Value : "";
        return first + Grams(match.Groups["amount"].Value, perUnit) + " g";
    });

    // An amount times the grams of its unit, in whole grams. "per" stays: "per pond" is "per 500 g".
    private static string Grams(string amount, int perUnit)
    {
        var lastWord = amount.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)[^1];
        if (!AmountWords.TryGetValue(lastWord, out var value))
        {
            var numbers = NumberSpans(amount);
            if (numbers.Count == 0)
            {
                return amount;
            }

            value = numbers[0].Value;
        }

        var grams = Math.Round(value * perUnit, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture);
        return lastWord.Equals("per", StringComparison.OrdinalIgnoreCase) ? "per " + grams : grams;
    }

    private static List<TranslationFlag> Flags(string source, string translation, IReadOnlySet<string> leftIn, Func<string, bool> isWord)
    {
        var flags = new List<TranslationFlag>();
        flags.AddRange(ScriptFlags(translation));
        flags.AddRange(NumberFlags(source, translation));
        flags.AddRange(UnitPairFlags(source, translation));
        foreach (var word in Words(translation).Distinct())
        {
            if (leftIn.Contains(word))
            {
                flags.Add(new TranslationFlag(TranslationFlagKind.Unit, word));
            }
            else if (!isWord(word))
            {
                flags.Add(new TranslationFlag(TranslationFlagKind.Word, word));
            }
        }

        return flags;
    }

    // The words of a text, lower case: split at - and /, then letters with an apostrophe inside kept.
    internal static List<string> Words(string text)
    {
        var words = new List<string>();
        foreach (var part in text.Split('-', '/'))
        {
            foreach (Match match in WordRegex.Matches(part))
            {
                words.Add(match.Value.Replace('’', '\'').ToLowerInvariant());
            }
        }

        return words;
    }

    // A letter outside the Latin blocks of Unicode.
    private static List<TranslationFlag> ScriptFlags(string text)
    {
        var odd = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.IsLetter(rune) && !IsLatin(rune.Value))
            {
                odd.Add(rune.ToString());
            }
        }

        return odd.Select(letter => new TranslationFlag(TranslationFlagKind.Script, letter)).ToList();
    }

    private static bool IsLatin(int codePoint) =>
        codePoint is <= 0x02AF or (>= 0x1D00 and <= 0x1DBF) or (>= 0x1E00 and <= 0x1EFF) or (>= 0x2C60 and <= 0x2C7F)
            or (>= 0xA720 and <= 0xA7FF) or (>= 0xAB30 and <= 0xAB6F);

    // The numbers of a text as a multiset: 1 ½ and 1 1/2 count as 1.5, ½ as 0.5, 2,5 as 2.5. A text whose numbers differ from
    // the source's is flagged ("a minute" to "1 minuut").
    private static List<TranslationFlag> NumberFlags(string source, string translation)
    {
        var sourceCounts = Counts(NumberSpans(source).Select(span => span.Value));
        var answerCounts = Counts(NumberSpans(translation).Select(span => span.Value));
        if (sourceCounts.Count == answerCounts.Count && sourceCounts.All(pair => answerCounts.GetValueOrDefault(pair.Key) == pair.Value))
        {
            return [];
        }

        var missing = FormatValues(Difference(sourceCounts, answerCounts));
        var added = FormatValues(Difference(answerCounts, sourceCounts));
        var change = string.Join(" ", new[] { missing.Length > 0 ? "-" + missing : "", added.Length > 0 ? "+" + added : "" }.Where(part => part.Length > 0));
        return [new TranslationFlag(TranslationFlagKind.Number, "number " + change)];
    }

    private static List<(double Value, int End)> NumberSpans(string text)
    {
        var spans = new List<(double, int)>();
        foreach (Match match in NumberRegex.Matches(text))
        {
            if (TryValue(match, out var value))
            {
                spans.Add((Math.Round(value, 3), match.Index + match.Length));
            }
        }

        return spans;
    }

    private static bool TryValue(Match match, out double value)
    {
        value = 0;
        if (match.Groups[1].Success)
        {
            if (!double.TryParse(match.Groups[1].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var whole))
            {
                return false;
            }

            value = whole + Fractions[match.Groups[2].Value];
            return true;
        }

        if (match.Groups[3].Success)
        {
            if (!double.TryParse(match.Groups[3].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var whole)
                || !double.TryParse(match.Groups[4].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var numerator)
                || !double.TryParse(match.Groups[5].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var denominator)
                || denominator == 0)
            {
                return false;
            }

            value = whole + numerator / denominator;
            return true;
        }

        if (match.Groups[6].Success)
        {
            var digits = match.Groups[6].Value;
            var plain = Thousands.IsMatch(digits) ? digits.Replace(",", "").Replace(".", "") : digits.Replace(',', '.');
            if (!double.TryParse(plain, NumberStyles.Number, CultureInfo.InvariantCulture, out var number))
            {
                return false;
            }

            if (match.Groups[7].Success)
            {
                if (!double.TryParse(match.Groups[7].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var divisor) || divisor == 0)
                {
                    return false;
                }

                number /= divisor;
            }

            value = number;
            return true;
        }

        value = Fractions[match.Groups[8].Value];
        return true;
    }

    // A number with a unit word after it, as (value, measure) pairs; the same measure on both sides is a match, so el = tbsp
    // and back. A pair that appears only in the answer with a measure the source does not have is a conversion; a pair that
    // is gone is lost.
    private static List<TranslationFlag> UnitPairFlags(string source, string translation)
    {
        var sourcePairs = UnitPairs(source);
        var answerPairs = UnitPairs(translation);
        var lost = Difference(sourcePairs, answerPairs);
        var added = Difference(answerPairs, sourcePairs);
        var sourceMeasures = sourcePairs.Keys.Select(pair => pair.Measure).ToHashSet();
        if (added.Count > 0 && added.Keys.Any(pair => !sourceMeasures.Contains(pair.Measure)))
        {
            return [new TranslationFlag(TranslationFlagKind.Unit, $"unit converted: {FormatPairs(lost)} -> {FormatPairs(added)}")];
        }

        if (lost.Count > 0)
        {
            return [new TranslationFlag(TranslationFlagKind.Unit, $"unit lost: {FormatPairs(lost)}")];
        }

        return [];
    }

    private static Dictionary<(double Value, string Measure), int> UnitPairs(string text)
    {
        var pairs = new Dictionary<(double, string), int>();
        foreach (var (value, end) in NumberSpans(text))
        {
            var match = UnitAfter.Match(text, end);
            if (match.Success && Units.TryGetValue(match.Groups[1].Value.ToLowerInvariant(), out var measure))
            {
                var key = (value, measure);
                pairs[key] = pairs.GetValueOrDefault(key) + 1;
            }
        }

        return pairs;
    }

    // A Dutch word passes when it is in the list or the allowed words, is a diminutive (-etje, -tje, -pje, -je) or -heid of a
    // list word, has an 's, or splits into two or three list words (each at least 3 letters, an optional linking s, e or en),
    // where one part may be an allowed word (andouilleworst).
    internal static bool IsDutchWord(string word, IReadOnlySet<string> list, IReadOnlySet<string> allowed)
    {
        if (BaseDutchWord(word, list, allowed))
        {
            return true;
        }

        if (word.EndsWith("'s", StringComparison.Ordinal) && BaseDutchWord(word[..^2], list, allowed))
        {
            return true;
        }

        for (var i = 3; i <= word.Length - 3; i++)
        {
            var head = word[..i];
            var rest = word[i..];
            if ((allowed.Contains(head) && (BaseDutchWord(rest, list, allowed) || Compound(rest, list, 3)))
                || (BaseDutchWord(head, list, allowed) && allowed.Contains(rest))
                || (list.Contains(head) && BaseDutchWord(rest, list, allowed)))
            {
                return true;
            }
        }

        return Compound(word, list, 3);
    }

    private static bool BaseDutchWord(string word, IReadOnlySet<string> list, IReadOnlySet<string> allowed)
    {
        if (list.Contains(word) || allowed.Contains(word))
        {
            return true;
        }

        foreach (var suffix in new[] { "etje", "tje", "pje", "je", "heid" })
        {
            if (word.EndsWith(suffix, StringComparison.Ordinal) && word.Length - suffix.Length >= 3 && list.Contains(word[..^suffix.Length]))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Compound(string word, IReadOnlySet<string> list, int partsLeft)
    {
        if (partsLeft == 1)
        {
            return word.Length >= 3 && list.Contains(word);
        }

        if (partsLeft < 3 && word.Length >= 3 && list.Contains(word))
        {
            return true;
        }

        for (var i = 3; i <= word.Length - 3; i++)
        {
            var head = word[..i];
            if (!list.Contains(head))
            {
                continue;
            }

            var rest = word[i..];
            foreach (var link in new[] { "", "s", "e", "en" })
            {
                if (rest.StartsWith(link, StringComparison.Ordinal) && rest.Length - link.Length >= 3 && Compound(rest[link.Length..], list, partsLeft - 1))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // An English word passes when it is in the list (British and American) or the allowed words, or is a simple suffix form:
    // -s, -es, -ed, -d, -ing, -ly, an 's, and for -ed/-ing also the e-restored or undoubled base (baked, running), for -es/-ed
    // the i to y base (studies).
    internal static bool IsEnglishWord(string word, IReadOnlySet<string> list)
    {
        if (list.Contains(word))
        {
            return true;
        }

        if (word.EndsWith("'s", StringComparison.Ordinal) && list.Contains(word[..^2]))
        {
            return true;
        }

        foreach (var suffix in new[] { "s", "es", "ed", "d", "ing", "ly" })
        {
            if (!word.EndsWith(suffix, StringComparison.Ordinal) || word.Length - suffix.Length < 2)
            {
                continue;
            }

            var baseWord = word[..^suffix.Length];
            if (list.Contains(baseWord))
            {
                return true;
            }

            if (suffix is "ed" or "ing")
            {
                if (list.Contains(baseWord + "e"))
                {
                    return true;
                }

                if (baseWord.Length > 2 && baseWord[^1] == baseWord[^2] && list.Contains(baseWord[..^1]))
                {
                    return true;
                }
            }

            if (suffix is "es" or "ed" && baseWord.EndsWith('i') && list.Contains(baseWord[..^1] + "y"))
            {
                return true;
            }
        }

        return false;
    }

    private static Dictionary<TKey, int> Counts<TKey>(IEnumerable<TKey> values) where TKey : notnull
    {
        var counts = new Dictionary<TKey, int>();
        foreach (var value in values)
        {
            counts[value] = counts.GetValueOrDefault(value) + 1;
        }

        return counts;
    }

    private static Dictionary<TKey, int> Difference<TKey>(Dictionary<TKey, int> first, Dictionary<TKey, int> second) where TKey : notnull
    {
        var result = new Dictionary<TKey, int>();
        foreach (var (key, count) in first)
        {
            var left = count - second.GetValueOrDefault(key);
            if (left > 0)
            {
                result[key] = left;
            }
        }

        return result;
    }

    private static string FormatValues(Dictionary<double, int> counts) =>
        string.Join(", ", counts.OrderBy(pair => pair.Key).SelectMany(pair => Enumerable.Repeat(FormatValue(pair.Key), pair.Value)));

    private static string FormatPairs(Dictionary<(double Value, string Measure), int> pairs) =>
        string.Join(", ", pairs.OrderBy(pair => pair.Key.Value).SelectMany(pair => Enumerable.Repeat($"{FormatValue(pair.Key.Value)} {pair.Key.Measure}", pair.Value)));

    private static string FormatValue(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
