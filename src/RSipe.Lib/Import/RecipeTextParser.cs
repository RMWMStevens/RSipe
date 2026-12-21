using RSipe.Lib.Text;

namespace RSipe.Lib.Import;

/// <summary>
/// Splits pasted text, such as a note from Google Keep, into a recipe: the name, how many it serves,
/// the ingredient lines and the steps. It looks for headings in Dutch and English ("Ingrediënten",
/// "Bereiding", "Ingredients", "Method"). Without headings, a line that starts with an amount is an
/// ingredient and any other line is a step. It runs in the browser, when the AI reader is not available;
/// the Import page sends the text to the AI first (<see cref="HasHeadings"/> says whether it has headings).
/// </summary>
public static class RecipeTextParser
{
    /// <summary>The most characters the Import screen takes.</summary>
    public const int TextMax = 20_000;

    private static readonly HashSet<string> IngredientHeadings =
        ["ingredienten", "ingredient", "ingredients", "benodigdheden", "boodschappen"];

    private static readonly HashSet<string> IntroHeadings =
        ["you will need", "what you need", "wat heb je nodig", "je hebt nodig"];

    private static readonly HashSet<string> StepHeadings =
        ["bereiding", "bereidingswijze", "werkwijze", "instructies", "instructions", "method", "directions", "steps", "stappen", "bereiden", "preparation"];

    private static readonly string[] YieldWords =
        ["personen", "persoon", "pers", "porties", "portie", "people", "persons", "servings", "serving", "serves", "portions"];

    // Words that give the amount of an ingredient line that has no number.
    private static readonly string[] AmountPhrases = ["to taste", "naar smaak", "as needed", "zo nodig"];

    private static readonly string[] YieldFiller = ["voor", "for", "aantal", "makes", "ongeveer", "about"];

    // Around a word of a yield line: "personen:", "(4", "personen."
    private static readonly char[] Marks = [':', ',', '(', ')', '.'];

    private enum Part
    {
        Start,
        Ingredients,
        Steps,
    }

    /// <summary>
    /// Whether the text has an ingredients or a steps heading. <see cref="Parse"/> uses the headings to
    /// split the text.
    /// </summary>
    public static bool HasHeadings(string text) => FindHeadings(ReadLines(text)).HasHeadings;

    /// <summary>
    /// Whether the text is an ingredients heading ("Ingrediënten", "## Ingredients:"), with or without
    /// markup or a colon. The AI reader sometimes echoes that heading as the section of its ingredient
    /// lines; the draft builder drops such a section.
    /// </summary>
    public static bool IsIngredientsHeading(string? text) =>
        text is not null && HeadingOf(text, allowIntro: true) == Part.Ingredients;

    private static List<string> ReadLines(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n')
            .Select(line => line.Replace(' ', ' ').Trim())
            .Where(line => line.Length > 0)
            .ToList();

    private static (bool HasHeadings, bool HasIngredientsHeading, bool HasStepsHeading, int FirstStepsHeading) FindHeadings(List<string> lines)
    {
        var firstStepsHeading = lines.FindIndex(line => HeadingOf(line, allowIntro: true) == Part.Steps);
        var hasStepsHeading = firstStepsHeading >= 0;
        var hasIngredientsHeading = lines.Where((line, index) => HeadingOf(line, allowIntro: !hasStepsHeading || index < firstStepsHeading) == Part.Ingredients).Any();
        return (hasIngredientsHeading || hasStepsHeading, hasIngredientsHeading, hasStepsHeading, firstStepsHeading);
    }

    /// <summary>Reads the text. Empty text gives an empty recipe.</summary>
    public static ImportedRecipe Parse(string text)
    {
        var lines = ReadLines(text);
        var (hasHeadings, hasIngredientsHeading, hasStepsHeading, firstStepsHeading) = FindHeadings(lines);

        var name = "";
        int? yield = null;
        var description = new List<string>();
        var ingredients = new List<ImportedLine>();
        var steps = new List<string>();
        string? section = null;
        var part = Part.Start;
        var stepsStarted = false;
        var first = true;

        // A sentence among the ingredients ends the list only when no later line starts with an amount.
        // A later step that starts with a number ("30 minuten laten rusten.") is no ingredient: it is a sentence.
        var lastAmountLine = lines.FindLastIndex(line => StartsWithAmount(line) && !(EndsLikeASentence(line) && HasThreeWords(LineScan.StripBullets(line))));

        for (var number = 0; number < lines.Count; number++)
        {
            var line = lines[number];
            if (hasHeadings && HeadingOf(line, allowIntro: part != Part.Steps) is { } heading)
            {
                part = heading;
                section = null;
                continue;
            }

            if (!hasHeadings)
            {
                // A yield line as the first line leaves the name to the line after it.
                if (first && yield is null && TryYield(line, onlyYield: true, out var firstYield))
                {
                    yield = firstYield;
                    continue;
                }

                if (first && !StartsWithAmount(line))
                {
                    name = StripMarkup(line).TrimEnd(':').Trim();
                    first = false;
                    if (yield is null && TryYield(line, onlyYield: false, out var yieldInName))
                    {
                        yield = yieldInName;
                    }
                    continue;
                }

                first = false;
                var stripped = StripStepNumber(line);
                if (stripped.Length == 0)
                    continue;
                if (TryYield(line, onlyYield: true, out var served))
                {
                    yield ??= served;
                }
                else if (stripped != LineScan.StripBullets(line))
                {
                    steps.Add(stripped);
                }
                else if (StartsWithAmount(line))
                {
                    ingredients.Add(new ImportedLine(LineScan.StripBullets(line), null));
                }
                else
                {
                    steps.Add(stripped);
                }
                continue;
            }

            switch (part)
            {
                case Part.Start:
                    // Without an ingredients heading, the lines from the first amount line on are ingredients.
                    // After the name, a section line ("Saus:") before the first amount line starts them too.
                    var startItem = LineScan.StripBullets(line);
                    var fromAmountLine = !hasIngredientsHeading && (ingredients.Count > 0 || StartsWithAmount(line));
                    var startsIngredients = fromAmountLine
                        || !hasIngredientsHeading && StripStepNumber(startItem).Length > 0 && IsSectionLine(startItem) && number + 1 < lines.Count && StartsWithAmount(lines[number + 1]);
                    // The name is the first line, unless it holds only the yield ("Ingrediënten voor 4 personen:") or,
                    // without an ingredients heading, it is an amount line. A name that holds a yield
                    // ("Lasagne voor 6 personen") sets it too.
                    if (name.Length == 0 && !fromAmountLine && !TryYield(line, onlyYield: true, out _))
                    {
                        name = StripMarkup(line).TrimEnd(':').Trim();
                        if (yield is null && TryYield(line, onlyYield: false, out var yieldInName))
                        {
                            yield = yieldInName;
                        }
                    }
                    else if (TryYield(line, onlyYield: fromAmountLine || yield is not null, out var servedAtStart))
                    {
                        // A second yield line is skipped; the first value stays.
                        yield ??= servedAtStart;
                    }
                    else if (!startsIngredients)
                    {
                        description.Add(line);
                    }
                    else if (StripStepNumber(startItem).Length > 0)
                    {
                        if (IsSectionLine(startItem))
                        {
                            section = StripMarkup(startItem).TrimEnd(':').Trim();
                        }
                        else
                        {
                            ingredients.Add(new ImportedLine(startItem, section));
                        }
                    }

                    break;
                case Part.Ingredients:
                    var item = LineScan.StripBullets(line);
                    if (StripStepNumber(item).Length == 0)
                        break;
                    // Without a steps heading, a numbered line or a sentence ends the list: it and the rest are steps.
                    if (!hasStepsHeading && !stepsStarted && (StripStepNumber(item) != item || number > lastAmountLine && IsSentence(item)))
                    {
                        stepsStarted = true;
                    }
                    if (stepsStarted)
                    {
                        steps.Add(StripStepNumber(item));
                    }
                    else if (TryYield(line, onlyYield: true, out var servedInList))
                    {
                        yield ??= servedInList;
                    }
                    else if (IsSectionLine(item))
                    {
                        section = StripMarkup(item).TrimEnd(':').Trim();
                    }
                    else
                    {
                        ingredients.Add(new ImportedLine(item, section));
                    }
                    break;
                default:
                    var step = StripStepNumber(line);
                    if (step.Length > 0)
                    {
                        steps.Add(step);
                    }
                    break;
            }
        }

        return new ImportedRecipe(
            name, description.Count > 0 ? string.Join(' ', description) : null, yield, ReadyInMinutes: null,
            SourceName: null, SourceLink: null, ingredients, steps);
    }

    // "Ingrediënten", "## Ingredients", "**Bereiding:**": the part a heading starts, or null.
    // An intro line ("You will need:") is an ingredients heading only before the steps heading: after it,
    // it can start the list of tools of the method.
    private static Part? HeadingOf(string line, bool allowIntro)
    {
        var word = TextNormalizer.Normalize(StripMarkup(line).TrimEnd(':'));
        if (IngredientHeadings.Contains(word) || allowIntro && IntroHeadings.Contains(word))
            return Part.Ingredients;
        return StepHeadings.Contains(word) ? Part.Steps : null;
    }

    // A line of at least three words, with no amount at its start, that ends in "." or "!": a step, not an ingredient.
    // "Salt to taste." is an ingredient line after the last amount line: it says how much.
    private static bool IsSentence(string line) =>
        !StartsWithAmount(line) && EndsLikeASentence(line) && HasThreeWords(line) && !EndsWithAmountPhrase(line);

    // A short line that ends in a phrase such as "to taste": at most three words before it ("Salt and pepper to taste.").
    // A longer one is a step ("Season the soup with salt to taste.", "Voeg zo nodig wat kookvocht toe.").
    private static bool EndsWithAmountPhrase(string line)
    {
        var text = line.TrimEnd('.', '!');
        foreach (var phrase in AmountPhrases)
        {
            if (text.EndsWith(phrase, StringComparison.OrdinalIgnoreCase)
                && (text.Length == phrase.Length || text[^(phrase.Length + 1)] == ' ')
                && text[..^phrase.Length].Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 3)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasThreeWords(string line) => line.Count(character => character == ' ') >= 2;

    private static bool EndsLikeASentence(string line) => line.EndsWith('.') || line.EndsWith('!');

    // A heading inside the ingredients: "Voor de saus:" or "## Sauce".
    private static bool IsSectionLine(string line) =>
        StripMarkup(line) is { Length: > 0 and <= 60 } bare && !char.IsAsciiDigit(bare[0]) && (bare.EndsWith(':') || line.StartsWith('#'));

    private static string StripMarkup(string line) => line.Trim().Trim('#', '*', '_', ' ').Trim();

    private static bool StartsWithAmount(string line)
    {
        var text = LineScan.StripBullets(line);
        return text.Length > 0 && (char.IsAsciiDigit(text[0]) || LineScan.Fractions.Any(fraction => fraction.Glyph == text[0]));
    }

    // Removes a number at the start of a step: "1.", "2)", "3:", "Stap 4:" and "Step 5".
    private static string StripStepNumber(string line)
    {
        var text = LineScan.StripBullets(line);
        var index = 0;
        foreach (var word in new[] { "stap ", "step " })
        {
            if (text.StartsWith(word, StringComparison.OrdinalIgnoreCase))
            {
                index = word.Length;
            }
        }

        var digitsStart = index;
        while (index < text.Length && char.IsAsciiDigit(text[index]))
        {
            index++;
        }
        if (index == digitsStart)
            return text;

        if (index < text.Length && text[index] is '.' or ')' or ':')
        {
            // "1.5 kg" and "3:30" hold a number, not a step number.
            if (index + 1 < text.Length && char.IsAsciiDigit(text[index + 1]))
                return text;
            index++;
        }
        else if (TryDashStepNumber(text, index, out var afterDash))
        {
            index = afterDash;
        }
        else if (digitsStart == 0 && index < text.Length)
        {
            return text;
        }

        // A line that is only a number ("1.", "Stap 3:", "2") gives an empty text.
        return text[index..].TrimStart();
    }

    // "1 - Kook" and "2 – Bak": a dash and a space after the number, and no number after the dash ("250 - 300 g bloem" is a range).
    private static bool TryDashStepNumber(string text, int index, out int end)
    {
        end = index;
        var dash = LineScan.SkipSpaces(text, index);
        if (dash + 1 >= text.Length || !LineScan.IsDash(text[dash]) || text[dash + 1] != ' ')
            return false;

        var next = LineScan.SkipSpaces(text, dash + 1);
        if (next >= text.Length || char.IsAsciiDigit(text[next]) || LineScan.Fractions.Any(fraction => fraction.Glyph == text[next]))
            return false;

        end = next;
        return true;
    }

    // "4 personen", "serves 4", "Voor 6 porties", "Aantal personen: 4": a line of at most five words
    // with a number right next to a word for people. "500 g pasta (voor 4 personen)" is an ingredient.
    // With onlyYield, which is for lines among the ingredients, the line holds nothing else than
    // numbers, yield words and filler words: "1 portie rijst" stays an ingredient.
    private static bool TryYield(string line, bool onlyYield, out int amount)
    {
        amount = 0;
        var words = new List<string>();
        foreach (var word in StripMarkup(line).ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            // "4 - 6" reads as "4-6". A dash anywhere else ("personen - 30") stays a word of its own.
            if (words.Count >= 2 && LineScan.IsDash(words[^1]) && char.IsAsciiDigit(words[^2][^1]) && char.IsAsciiDigit(word[0]))
            {
                words[^2] += words[^1] + word;
                words.RemoveAt(words.Count - 1);
                continue;
            }

            // "4 tot 6" and "4 a 6" read as "4-6" too.
            if (words.Count >= 2 && LineScan.AmountRangeWords.Contains(words[^1]) && char.IsAsciiDigit(words[^2][^1]) && char.IsAsciiDigit(word[0]))
            {
                words[^2] += "-" + word;
                words.RemoveAt(words.Count - 1);
                continue;
            }

            // "4 -6" and "4- 6" read as "4-6" too.
            if (words.Count >= 1 && (
                char.IsAsciiDigit(words[^1][^1]) && word.Length > 1 && LineScan.IsDash(word[0]) && char.IsAsciiDigit(word[1])
                || words[^1].Length > 1 && LineScan.IsDash(words[^1][^1]) && char.IsAsciiDigit(words[^1][^2]) && char.IsAsciiDigit(word[0])))
            {
                words[^1] += word;
                continue;
            }

            words.Add(word);
        }

        // A dash on its own is no word for the limit.
        if (words.Count(word => !LineScan.IsDash(word)) > 5)
            return false;

        for (var index = 0; index < words.Count; index++)
        {
            if (!YieldWords.Contains(words[index].Trim(Marks)))
                continue;
            // "Serves – 4": a lone dash between the word and a last number. "personen - 30 minuten" holds more after the number.
            if (index > 0 && TryNumber(words[index - 1], out amount) || index + 1 < words.Count && TryNumber(words[index + 1], out amount)
                || index + 3 == words.Count && LineScan.IsDash(words[index + 1]) && TryNumber(words[index + 2], out amount))
            {
                if (!onlyYield || words.All(IsYieldPart))
                    return true;
                break;
            }
        }

        amount = 0;
        return false;
    }

    private static bool IsYieldPart(string word) =>
        LineScan.IsDash(word) || TryNumber(word, out _) || YieldFiller.Contains(word.Trim(Marks)) || YieldWords.Contains(word.Trim(Marks))
        || IngredientHeadings.Contains(TextNormalizer.Normalize(word.Trim(Marks)));

    // A number or a range such as "4-6", which reads as its lower number, like a range in an ingredient line.
    private static bool TryNumber(string word, out int number)
    {
        var text = word.Trim(Marks);
        var dash = text.AsSpan().IndexOfAny('-', '–', '—');
        if (dash > 0)
        {
            text = text[..dash];
        }
        return int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out number) && number is >= 1 and <= 1000;
    }
}
