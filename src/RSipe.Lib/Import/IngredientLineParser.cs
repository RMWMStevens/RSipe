using System.Text;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;
using static RSipe.Lib.Import.LineScan;

namespace RSipe.Lib.Import;

/// <summary>
/// Reads one ingredient line such as "1 1/2 cups plain flour, sifted": amount, unit, ingredient and
/// note. It matches the name exactly (ignoring case, accents, and singular or plural, in either
/// language) with the catalogue, or with a short name that only one ingredient has, turns US units into metric ones and keeps what it can't read as a
/// name for the author to check. A word such as "can" or "pak" goes into the note, as a count or after a weight, and so do words
/// such as "to taste" at the end. "paprika" follows <see cref="PaprikaWord"/>. A line that names several known ingredients
/// ("zout en peper") gives one line each (<see cref="ParseLines"/>). One parser serves every way of importing.
/// </summary>
public sealed class IngredientLineParser
{
    private readonly IngredientNames _names;
    private readonly IReadOnlyDictionary<int, int> _gramsPerCup;
    private readonly string? _language;

    /// <param name="catalogue">The ingredients a name can match.</param>
    /// <param name="gramsPerCup">The grams in a cup of an ingredient, by ingredient id; may be empty.</param>
    /// <param name="language">The language of the recipe.</param>
    public IngredientLineParser(IReadOnlyList<IngredientName> catalogue, IReadOnlyDictionary<int, int> gramsPerCup, string? language)
    {
        _gramsPerCup = gramsPerCup;
        _language = language;
        _names = new IngredientNames(catalogue);
    }

    /// <summary>
    /// Reads one line, and gives a line for each ingredient when it names several known ones joined by "en", "and", "&amp;",
    /// "+" or a comma, without an amount or with a pinch. Such a line with another amount stays one line, to check.
    /// </summary>
    public IReadOnlyList<ParsedLine> ParseLines(string line)
    {
        var (parsed, parts, _) = Read(line);
        return parts.Count > 0 ? parts : [parsed];
    }

    /// <summary>Reads one line as one ingredient. An empty line gives a line to check with no name.</summary>
    public ParsedLine Parse(string line) => Read(line).Line;

    internal ParsedLine ParseWithConversionIngredient(string line, IngredientName ingredient) =>
        Read(line, conversionIngredient: ingredient).Line;

    // The suggestion puts its amount first; compare that number before conversion with the original's numbers.
    internal static bool HasOriginalAmount(string original, string suggestion)
    {
        var suggested = Amounts(suggestion);
        return suggested.Count > 0 && Amounts(original).Contains(suggested[0]);
    }

    /// <summary>
    /// Reads an AI suggestion only when it gives one ingredient by its exact Dutch or English catalogue name.
    /// Plurals, short names, aliases, splits and a gap in the ingredient name do not count.
    /// </summary>
    public ParsedLine? ParseCatalogueSuggestion(string line)
    {
        var (parsed, parts, name) = Read(line);
        if (parts.Count > 0 || parsed.Ingredient is not { } ingredient || Gaps.HasGap(name))
            return null;

        return string.Equals(name, ingredient.NameNl, StringComparison.Ordinal) || string.Equals(name, ingredient.NameEn, StringComparison.Ordinal)
            ? parsed
            : null;
    }

    private (ParsedLine Line, IReadOnlyList<ParsedLine> Parts, string Name) Read(
        string line, IngredientName? conversionIngredient = null)
    {
        var text = Clean(line);
        var index = 0;

        // A gap where the amount stands ("... g bloem"): the amount is unknown. The rest of the line is
        // read as it is, and the gap stays visible in the note.
        var gapInAmount = text.StartsWith(Gaps.Marker, StringComparison.Ordinal);
        if (gapInAmount)
        {
            index = Gaps.Marker.Length;
            while (index < text.Length && text[index] == '.')
            {
                index++;
            }

            index = SkipSpaces(text, index);
        }

        decimal? amount = null;
        if (!gapInAmount && TryReadAmount(text, ref index, out var read, out var unreadable))
        {
            if (unreadable)
                return (Unread(text), [], "");
            amount = read;
        }

        index = SkipSpaces(text, index);
        var unit = Unit.None;
        var factor = 1m;
        var us = UsUnit.None;
        // A unit word that converts (a US unit, dl, cl, ons, pond) is not taken when a gap stands where the
        // amount goes: without an amount nothing converts, so the word goes into the note and the line keeps
        // no unit.
        var gapUnitWord = "";
        // A word such as "can": the line is a count, and the word goes into the note.
        var countWord = "";
        var check = false;
        // A stick of anything but butter ("1 stick cinnamon") is a count: the word stays in the name.
        // A line whose whole name is a catalogue name keeps its first word: "1 pak choi" is pak choi. A count word goes
        // all the same when the rest is a name too: "1 takje rozemarijn" is a search word as a whole, and still a sprig.
        if (TryReadUnit(text, index, amount is null && !gapInAmount, out var unitEnd, out var word)
            && (!StartsWithKnownName(text, index) || word.InNote && IsKnownName(text[unitEnd..]))
            && (word.Us != UsUnit.StickOfButter || MentionsButter(text[unitEnd..])))
        {
            if (gapInAmount && (word.Us != UsUnit.None || word.Factor != 1m))
            {
                gapUnitWord = text[index..unitEnd].Trim();
                index = SkipOf(text, SkipSpaces(text, unitEnd));
            }
            else
            {
                (unit, factor, us) = (word.Unit, word.Factor, word.Us);
                var afterAmounts = SkipAlternativeAmount(text, unitEnd);
                if (word.InNote)
                {
                    // In "1 tin/400g tomatoes" the second amount is the only weight, not the same one again: it stays in the note.
                    countWord = text[index..unitEnd].Trim().Split(' ')[^1] + text[unitEnd..afterAmounts].TrimEnd();
                    check = word.Check || afterAmounts != unitEnd;
                }

                if (!gapInAmount)
                {
                    amount ??= 1m;
                }

                index = SkipOf(text, SkipSpaces(text, afterAmounts));
            }
        }
        else if (!gapInAmount && amount is null && TryReadArticle(text, index, out var afterArticle) && IsKnownName(text[afterArticle..]))
        {
            // "een ui", "an egg": the article is the amount 1. "een beetje zout" and "a few sprigs of
            // thyme" are no amount: the article starts a word for a quantity.
            amount = 1m;
            index = afterArticle;
        }

        var (name, note, joined, joinedNote) = SplitNote(text[index..]);
        if (name.Length == 0 || LooksLikeLeftoverAmount(name))
            return (Unread(text), [], name);

        // "400 g can chopped tomatoes", "1 (400 g) tin tomatoes": a count word after the weight or the bracket. The amount and
        // unit stay, and the word goes into the note, when the rest is a known name and the whole is not.
        if (amount is not null && countWord.Length == 0 && unit is Unit.None or Unit.Gram or Unit.Kilogram or Unit.Millilitre or Unit.Litre
            && !IsKnownName(name))
        {
            var wordEnd = 0;
            if (TryReadUnitWord(name, ref wordEnd, out var pack) && pack.InNote && name[SkipOf(name, SkipSpaces(name, wordEnd))..] is var rest
                && IsKnownName(rest))
            {
                // With a weight, a word such as "slice" needs no mark: the weight is the amount.
                (countWord, name, check) = (name[..wordEnd], rest, check || (unit == Unit.None && pack.Check));
            }
        }

        var counted = amount is not null && countWord.Length == 0;
        var ingredient = _names.Find(name, unit, counted, _language);

        // A comma can join ingredients ("zout, peper") or start the note ("ui, gesnipperd"): all of it is ingredients,
        // else the name before the comma may name several.
        var parts = _names.Split(joined);
        var partsNote = joinedNote;
        if (parts.Count == 0 && ingredient is null)
        {
            (parts, partsNote) = (_names.Split(name), note);
        }

        // Only a line without an amount, or with a pinch, can be taken apart: another amount is for the whole.
        var divisible = !gapInAmount && countWord.Length == 0 && !Gaps.HasGap(text) && us == UsUnit.None
            && (unit == Unit.Pinch || (amount is null && unit == Unit.None));
        if (parts.Count > 0 && divisible)
        {
            var lines = parts.Select(part => _names.Find(part, unit, counted, _language)!)
                .Select(found => new ParsedLine(amount, unit, found, "", partsNote, ToCheck: false, UsConverted: false))
                .ToList();
            return (lines[0], lines, name);
        }

        check |= parts.Count > 0;
        if (countWord.Length > 0)
        {
            note = note.Length == 0 ? countWord : countWord + ", " + note;
        }

        var converted = us != UsUnit.None;
        UkValue? uk = null;
        if (converted)
        {
            // A pint, quart, gallon or fluid ounce may be a UK one: the line keeps the US value, and the author checks it.
            uk = UkUnits.Of(amount!.Value, us);
            var conversion = conversionIngredient ?? ingredient;
            int? gramsPerCup = conversion is not null && _gramsPerCup.TryGetValue(conversion.Id, out var grams) ? grams : null;
            (var metricAmount, unit) = UsUnits.ToMetric(amount!.Value, us, gramsPerCup);
            amount = metricAmount;
        }
        else if (factor != 1m)
        {
            amount *= factor;
        }

        // A conversion can lift an amount over the save limit: "2000 dl" is 200,000 ml.
        if (amount > RecipeRules.AmountMax)
            return (Unread(text), [], name);

        return (new ParsedLine(amount, unit, ingredient, ingredient is null ? name : "",
            gapInAmount ? GapNote(note, gapUnitWord) : note, ToCheck: Gaps.HasGap(text) || uk is not null || check, converted, uk), [], name);
    }

    // The gap that stood where the amount stands, kept visible in the note, with the unit word when that
    // word was not taken as the unit.
    private static string GapNote(string note, string unitWord)
    {
        var gap = unitWord.Length == 0 ? Gaps.Marker : Gaps.Marker + " " + unitWord;
        return note.Length == 0 ? gap : gap + ", " + note;
    }

    // A line that can't be read whole: its text is the name, and the author checks it.
    private static ParsedLine Unread(string text) =>
        new(Amount: null, Unit.None, Ingredient: null, text, Note: "", ToCheck: true, UsConverted: false);

    private static string Clean(string line)
    {
        // The ellipsis character is the same gap as three dots.
        line = line.Replace("…", Gaps.Marker, StringComparison.Ordinal);
        var text = line.Replace(' ', ' ').Replace(' ', ' ').Replace('\t', ' ');
        foreach (var (glyph, replacement) in Fractions)
        {
            // A gap attached to a fraction sign stays attached: the amount is cut there.
            text = text.Replace(glyph + Gaps.Marker, " " + replacement + Gaps.Marker, StringComparison.Ordinal)
                .Replace(Gaps.Marker + glyph, Gaps.Marker + replacement + " ", StringComparison.Ordinal);
            text = text.Replace(glyph.ToString(), " " + replacement + " ", StringComparison.Ordinal);
        }

        var collapsed = new StringBuilder(text.Length);
        foreach (var character in text.Trim())
        {
            if (character == ' ' && collapsed.Length > 0 && collapsed[^1] == ' ')
                continue;
            collapsed.Append(character);
        }

        return LineScan.StripBullets(collapsed.ToString());
    }

    private static List<decimal> Amounts(string line)
    {
        var text = Clean(line);
        var amounts = new List<decimal>();
        var index = 0;
        while (index < text.Length)
        {
            if (!char.IsAsciiDigit(text[index]))
            {
                index++;
                continue;
            }

            var start = index;
            if (TryReadAmount(text, ref index, out var amount, out var unreadable) && !unreadable
                && !GapTouchesNumber(text, start, index) && !GapLeadsToNumber(text, start))
            {
                amounts.Add(amount);
            }

            if (index == start)
            {
                index++;
            }
        }

        return amounts;
    }

    // A gap right after the number cuts it. One after a space does so at the start of the line, where it can
    // only be the rest of the amount; later, a readable amount after a name may have a gap after it.
    private static bool GapTouchesNumber(string text, int start, int end)
    {
        var after = SkipSpaces(text, end);
        return text.AsSpan(after).StartsWith(Gaps.Marker, StringComparison.Ordinal) && (after == end || start == 0);
    }

    // A gap before the number, joined to it as inside an amount ("...50", "1... to 2"), cuts it too. A gap
    // that ends a word is the name's when only spaces and dashes come between ("avocad... - 3").
    private static bool GapLeadsToNumber(string text, int start)
    {
        var index = start;
        var dashesOnly = true;
        while (index > 0)
        {
            if (text.AsSpan(0, index).EndsWith(Gaps.Marker, StringComparison.Ordinal))
            {
                var word = text.AsSpan(0, index).TrimEnd(". ");
                return !(dashesOnly && text[start - 1] == ' ' && word.Length > 0 && char.IsLetter(word[^1]));
            }

            var previous = text[index - 1];
            if (previous == ' ' || IsDash(previous))
            {
                index--;
                continue;
            }

            dashesOnly = false;
            if (!char.IsLetterOrDigit(previous))
            {
                index--;
                continue;
            }

            var length = AmountJoinWords.FirstOrDefault(word => IsWordAt(text, index - word.Length, word))?.Length;
            if (length is null)
                return false;
            index -= length.Value;
        }

        return false;
    }

    // Whether a gap follows the number that ends at index, with a sign or a joining word in between, in any
    // number and order: "1,...", "1 to...", "1 - to tot ...". Then a part of the amount is unreadable.
    private static bool AmountRunsIntoGap(string text, int index)
    {
        var joined = false;
        while (true)
        {
            index = SkipSpaces(text, index);
            // A bracket starts a remark: a gap inside one ("2 (...) eieren") cuts the remark, not the amount.
            if (index >= text.Length || text[index] == '(')
                return false;
            if (text.AsSpan(index).StartsWith(Gaps.Marker, StringComparison.Ordinal))
                return joined;

            if (!char.IsLetterOrDigit(text[index]))
            {
                index++;
            }
            else if (AmountJoinWords.FirstOrDefault(word => IsWordAt(text, index, word)) is { } word)
            {
                index += word.Length;
            }
            else
            {
                return false;
            }

            joined = true;
        }
    }

    // Whether the text holds the word at start, with no letter right before or after it.
    private static bool IsWordAt(string text, int start, string word) =>
        start >= 0 && start + word.Length <= text.Length
        && string.Compare(text, start, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) == 0
        && (start == 0 || !char.IsLetter(text[start - 1]))
        && (start + word.Length == text.Length || !char.IsLetter(text[start + word.Length]));

    // Reads "200", "1,5", "3/4", "1 1/2" and a range such as "2-3" (the lower number counts).
    // Returns false when the line has no amount. unreadable is true when it starts like one and isn't.
    private static bool TryReadAmount(string text, ref int index, out decimal amount, out bool unreadable)
    {
        amount = 0;
        unreadable = false;
        if (index >= text.Length || !char.IsAsciiDigit(text[index]))
            return false;

        var token = ReadNumber(text, ref index);
        if (!token.Contains('/', StringComparison.Ordinal) && index + 1 < text.Length && text[index] == ' ' && char.IsAsciiDigit(text[index + 1]))
        {
            var lookahead = index + 1;
            var next = ReadNumber(text, ref lookahead);
            if (IsFraction(next))
            {
                token = token + " " + next;
                index = lookahead;
            }
        }

        if (IsAmbiguousSeparator(token) || !AmountText.TryParse(token, out amount) || amount <= 0 || amount > RecipeRules.AmountMax)
        {
            unreadable = true;
            return true;
        }

        SkipRangeEnd(text, token, ref index, ref amount);
        unreadable = AmountRunsIntoGap(text, index);
        return true;
    }

    // Moves index past the upper number of a range, or adds the fraction of "1-1/2" to amount.
    private static void SkipRangeEnd(string text, string token, ref int index, ref decimal amount)
    {
        var rangeStart = SkipSpaces(text, index);
        var separatorEnd = RangeSeparatorEnd(text, rangeStart);
        if (separatorEnd < 0)
            return;

        var upper = SkipSpaces(text, separatorEnd);
        if (upper >= text.Length || !char.IsAsciiDigit(text[upper]))
            return;

        var upperText = ReadNumber(text, ref upper);
        if (rangeStart == index && IsFraction(upperText) && token.All(char.IsAsciiDigit)
            && AmountText.TryParse(upperText, out var fraction))
        {
            // "1-1/2" is a mixed number written with a dash: one and a half, not the range "1 to 1/2".
            amount += fraction;
            index = upper;
            return;
        }

        var upperFraction = upper;
        if (upperFraction + 1 < text.Length && text[upperFraction] == ' ' && char.IsAsciiDigit(text[upperFraction + 1]))
        {
            var lookahead = upperFraction + 1;
            if (IsFraction(ReadNumber(text, ref lookahead)))
            {
                upper = lookahead;
            }
        }

        index = upper;
    }

    // Whether the text, without its note, is exactly the name of a catalogue ingredient.
    private bool IsKnownName(string text)
    {
        return _names.Find(SplitNote(text).Name) is not null;
    }

    // Whether the text from start, with or without "a" or "een" before it, is exactly the name of a catalogue ingredient.
    private bool StartsWithKnownName(string text, int start) =>
        IsKnownName(text[start..]) || TryReadArticle(text, start, out var after) && IsKnownName(text[after..]);

    // UK lines give a second amount in another unit: "250g/9oz plain flour", "300ml/½ pint double cream".
    // Returns where the line goes on after "/9oz", or end when there is no such part.
    private static int SkipAlternativeAmount(string text, int end)
    {
        if (end >= text.Length || text[end] != '/')
            return end;

        // Clean puts spaces around a fraction sign, so "300ml/½ pint" reads "300ml/ 1/2 pint".
        var index = SkipSpaces(text, end + 1);
        if (!TryReadAmount(text, ref index, out _, out var unreadable) || unreadable)
            return end;

        index = SkipSpaces(text, index);
        return TryReadUnitWord(text, ref index, out _) ? index : end;
    }

    // A name that starts with more of an amount: "+ 2 tbsp sugar", "x 400 g tomaten", "400 g tomaten".
    // The line is left to the author. "5-spice powder" and "7up" are names.
    // So does a name that starts with a stray mark ("/9oz", ". 200 g", ") 3 eieren", "-Ingredient") or a one-letter
    // word ("c. sugar", "T butter": a unit this parser does not know).
    private static bool LooksLikeLeftoverAmount(string name)
    {
        if (name[0] is '+' or '×' or '/' or '.' or ')' || IsDash(name[0]))
            return true;
        if (name.Length > 1 && name[0] is 'x' or 'X' && (char.IsAsciiDigit(name[1]) || name.Length > 2 && name[1] == ' ' && char.IsAsciiDigit(name[2])))
            return true;
        if (name.Length > 1 && char.IsLetter(name[0]) && (name[1] == ' ' || name[1] == '.' && (name.Length == 2 || name[2] == ' ')))
            return true;
        if (name.Length > 1 && char.IsAsciiDigit(name[0]) && !name.StartsWith("00 ", StringComparison.Ordinal) && (name[1] is ' ' or '/' or ',' or '.' || char.IsAsciiDigit(name[1])))
            return true;

        // "4oz potatoes": an amount with a unit word.
        var index = 0;
        if (!TryReadAmount(name, ref index, out _, out var unreadable) || unreadable)
            return false;

        index = SkipSpaces(name, index);
        return TryReadUnitWord(name, ref index, out _);
    }

    // What can stand between an amount and its unreadable rest.
    private static readonly string[] AmountJoinWords = [.. LineScan.AmountRangeWords, "x", "en", "and", "t/m"];

    // Where a range separator at start ends: a dash, or one of the range words and the space after it
    // ("2 to 3 cups", "2 a 3"). Returns -1 when there is none.
    private static int RangeSeparatorEnd(string text, int start)
    {
        if (start < text.Length && LineScan.IsDash(text[start]))
            return start + 1;

        foreach (var word in LineScan.AmountRangeWords)
        {
            var spaceAt = start + word.Length;
            if (spaceAt < text.Length && text[spaceAt] == ' ' && string.Compare(text, start, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) == 0)
                return spaceAt;
        }

        return -1;
    }

    // "1,000" and "1.000": English pages write a thousand with a comma and Dutch pages with a point,
    // and either can be three decimals. The line can't tell which, so it is left to the author.
    private static bool IsAmbiguousSeparator(string token)
    {
        var separator = token.LastIndexOfAny([',', '.']);
        return separator > 0 && token[0] != '0' && token.Length - separator - 1 == 3
            && token.All(character => char.IsAsciiDigit(character) || character is ',' or '.');
    }

    // A run of digits, points, commas and slashes, without a separator at its end ("200." is 200).
    private static string ReadNumber(string text, ref int index)
    {
        var start = index;
        while (index < text.Length && (char.IsAsciiDigit(text[index]) || text[index] is '.' or ',' or '/'))
        {
            index++;
        }
        while (index > start + 1 && text[index - 1] is '.' or ',' or '/')
        {
            index--;
        }
        return text[start..index];
    }

    private static bool IsFraction(string token)
    {
        var slash = token.IndexOf('/', StringComparison.Ordinal);
        return slash > 0 && slash < token.Length - 1 && token[..slash].All(char.IsAsciiDigit) && token[(slash + 1)..].All(char.IsAsciiDigit);
    }

    // "een" or "a" or "an" with something after it: returns where that something starts.
    private static bool TryReadArticle(string text, int start, out int end)
    {
        end = start;
        var index = start;
        if (!TryReadWord(text, ref index, out var article) || article.ToLowerInvariant() is not ("een" or "a" or "an"))
            return false;

        index = SkipSpaces(text, index);
        if (index >= text.Length)
            return false;

        end = index;
        return true;
    }

    // Reads a unit word at start. Without an amount only a pinch counts ("pinch of salt"), and a
    // leading "a" or "een" before a unit gives an amount of 1.
    private static bool TryReadUnit(string text, int start, bool noAmount, out int end, out UnitWord unit)
    {
        end = start;
        unit = default;
        var index = start;
        if (noAmount && TryReadWord(text, ref index, out var article) && article.ToLowerInvariant() is "een" or "a" or "an")
        {
            index = SkipSpaces(text, index);
            if (!TryReadUnitWord(text, ref index, out unit))
                return false;
            end = index;
            return true;
        }

        index = start;
        if (!TryReadUnitWord(text, ref index, out unit) || (noAmount && unit.Unit != Unit.Pinch))
            return false;
        end = index;
        return true;
    }

    private static bool TryReadUnitWord(string text, ref int index, out UnitWord unit)
    {
        unit = default;
        var start = index;
        if (!TryReadWord(text, ref index, out var word))
            return false;

        var lower = word.TrimEnd('.').ToLowerInvariant();
        if (lower is "fl" or "fluid")
        {
            var second = SkipSpaces(text, index);
            if (TryReadWord(text, ref second, out var next) && next.TrimEnd('.').ToLowerInvariant() is "oz" or "ounce" or "ounces")
            {
                unit = new UnitWord(Unit.Millilitre, 1m, UsUnit.FluidOunce);
                index = second;
                return true;
            }

            index = start;
            return false;
        }

        if (UnitWords.TryGet(word, out unit))
            return true;

        index = start;
        return false;
    }

    // Letters, "(s)" after them, a point that ends the word ("tsp."), and two letters with a point after each
    // ("e.l.", "t.l.": the Dutch el and tl).
    private static bool TryReadWord(string text, ref int index, out string word)
    {
        var start = index;
        var end = index;
        while (end < text.Length && char.IsLetter(text[end]))
        {
            end++;
        }
        if (end == start)
        {
            word = "";
            return false;
        }

        if (end - start == 1 && end + 2 < text.Length && text[end] == '.' && char.IsLetter(text[end + 1]) && text[end + 2] == '.'
            && (end + 3 == text.Length || text[end + 3] == ' '))
        {
            end += 3;
            word = text[start..end];
            index = end;
            return true;
        }

        if (string.CompareOrdinal(text, end, "(s)", 0, 3) == 0)
        {
            end += 3;
        }
        else if (end < text.Length && text[end] == '.' && (end + 1 == text.Length || text[end + 1] == ' '))
        {
            end++;
        }

        word = text[start..end];
        index = end;
        return true;
    }

    // "2 cups of flour" and "2 el van de saus": the filler word after a unit is not part of the name.
    private static int SkipOf(string text, int index)
    {
        var next = index;
        if (TryReadWord(text, ref next, out var word) && word.ToLowerInvariant() is "of" or "van" && next < text.Length && text[next] == ' ')
            return SkipSpaces(text, next);
        return index;
    }

    private static bool MentionsButter(string name) =>
        name.Contains("butter", StringComparison.OrdinalIgnoreCase) || name.Contains("boter", StringComparison.OrdinalIgnoreCase);

    // The name is the text before the first comma, without brackets; the note is the text in brackets
    // and the text after the comma. Joined is the text without brackets with its commas, for a line that names several
    // ingredients, and JoinedNote is its note. Words such as "to taste" at the end of the name or of Joined go into the note.
    private static (string Name, string Note, string Joined, string JoinedNote) SplitNote(string text)
    {
        var name = new StringBuilder();
        var afterComma = new StringBuilder();
        var bracketNotes = new List<string>();
        var bracket = new StringBuilder();
        var depth = 0;
        var inComma = false;
        foreach (var character in text)
        {
            if (character == '(')
            {
                if (depth++ > 0)
                {
                    bracket.Append(character);
                }
            }
            else if (character == ')' && depth > 0)
            {
                if (--depth == 0)
                {
                    bracketNotes.Add(bracket.ToString().Trim());
                    bracket.Clear();
                }
                else
                {
                    bracket.Append(character);
                }
            }
            else if (depth > 0)
            {
                bracket.Append(character);
            }
            else if (character == ',' && !inComma)
            {
                inComma = true;
            }
            else
            {
                (inComma ? afterComma : name).Append(character);
            }
        }

        if (bracket.Length > 0)
        {
            bracketNotes.Add(bracket.ToString().Trim());
        }
        var after = afterComma.ToString().Trim();
        var (bare, phrase) = IngredientNames.CutAmountPhrase(Bare(name.ToString()));
        var (joined, joinedPhrase) = IngredientNames.CutAmountPhrase(Bare(inComma ? $"{name}, {after}" : name.ToString()));

        return (bare, Notes([phrase, .. bracketNotes, after]), joined, Notes([joinedPhrase, .. bracketNotes]));

        static string Notes(IEnumerable<string> notes) => string.Join(", ", notes.Where(note => note.Length > 0));
    }

    private static string Bare(string name)
    {
        // A gap at the end of the name stays: the author sees that a word is missing.
        var bare = Collapse(name).TrimEnd(':', ';');
        return bare.EndsWith(Gaps.Marker, StringComparison.Ordinal) ? bare : bare.TrimEnd('.', ':', ';');
    }

    private static string Collapse(string text) => string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
