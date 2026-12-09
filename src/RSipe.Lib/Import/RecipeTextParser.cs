using RSipe.Lib.Text;

namespace RSipe.Lib.Import;

/// <summary>What <see cref="RecipeTextParser"/> found.</summary>
/// <param name="Recipe">The recipe as far as the text gave it.</param>
/// <param name="HasHeadings">True when the text has an ingredients or a steps heading. Without one, the split into ingredients and steps is a guess.</param>
public sealed record ParsedText(ImportedRecipe Recipe, bool HasHeadings);

/// <summary>
/// Splits pasted text, such as a note from Google Keep, into a recipe: the name, how many it serves,
/// the ingredient lines and the steps. It looks for headings in Dutch and English ("Ingrediënten",
/// "Bereiding", "Ingredients", "Method"). Without headings, a line that starts with an amount is an
/// ingredient and any other line is a step. It runs in the browser, so pasted text never leaves the
/// phone.
/// </summary>
public static class RecipeTextParser
{
    /// <summary>The most characters the Import screen takes.</summary>
    public const int TextMax = 20_000;

    private static readonly HashSet<string> IngredientHeadings =
        ["ingredienten", "ingredient", "ingredients", "benodigdheden", "boodschappen"];

    private static readonly HashSet<string> StepHeadings =
        ["bereiding", "bereidingswijze", "werkwijze", "instructies", "instructions", "method", "directions", "steps", "stappen"];

    private static readonly string[] YieldWords =
        ["personen", "persoon", "pers.", "porties", "portie", "people", "persons", "servings", "serving", "serves", "portions"];

    private static readonly string[] Bullets = ["-", "*", "•", "▢", "☐", "□", "▪", "●", "·"];

    private enum Part
    {
        Start,
        Ingredients,
        Steps,
    }

    /// <summary>Reads the text. Empty text gives an empty recipe.</summary>
    public static ParsedText Parse(string text)
    {
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n')
            .Select(line => line.Replace(' ', ' ').Trim())
            .Where(line => line.Length > 0)
            .ToList();
        var hasHeadings = lines.Any(line => HeadingOf(line) is not null);

        var name = "";
        int? yield = null;
        var description = new List<string>();
        var ingredients = new List<ImportedLine>();
        var steps = new List<string>();
        string? section = null;
        var part = Part.Start;
        var first = true;

        foreach (var line in lines)
        {
            if (hasHeadings && HeadingOf(line) is { } heading)
            {
                part = heading;
                section = null;
                first = false;
                continue;
            }

            if (!hasHeadings)
            {
                if (first && !StartsWithAmount(line))
                {
                    name = StripMarkup(line);
                    first = false;
                    continue;
                }

                first = false;
                if (yield is null && TryYield(line, out var served))
                    yield = served;
                else if (StartsWithAmount(line))
                    ingredients.Add(new ImportedLine(StripBullet(line), null));
                else
                    steps.Add(StripStepNumber(line));
                continue;
            }

            switch (part)
            {
                case Part.Start:
                    if (name.Length == 0)
                        name = StripMarkup(line);
                    else if (yield is null && TryYield(line, out var servedAtStart))
                        yield = servedAtStart;
                    else
                        description.Add(line);
                    break;
                case Part.Ingredients:
                    if (yield is null && TryYield(line, out var servedInList))
                        yield = servedInList;
                    else if (IsSectionLine(line))
                        section = StripMarkup(line).TrimEnd(':').Trim();
                    else
                        ingredients.Add(new ImportedLine(StripBullet(line), section));
                    break;
                default:
                    steps.Add(StripStepNumber(line));
                    break;
            }
        }

        var recipe = new ImportedRecipe(
            name, description.Count > 0 ? string.Join(' ', description) : null, yield, ReadyInMinutes: null,
            SourceName: null, SourceLink: null, ingredients, steps);
        return new ParsedText(recipe, hasHeadings);
    }

    // "Ingrediënten", "## Ingredients", "**Bereiding:**": the part a heading starts, or null.
    private static Part? HeadingOf(string line)
    {
        var word = TextNormalizer.Normalize(StripMarkup(line).TrimEnd(':'));
        if (IngredientHeadings.Contains(word))
            return Part.Ingredients;
        return StepHeadings.Contains(word) ? Part.Steps : null;
    }

    // A heading inside the ingredients: "Voor de saus:" or "## Sauce".
    private static bool IsSectionLine(string line) =>
        line.Length <= 60 && !char.IsAsciiDigit(line[0]) && (line.EndsWith(':') || line.StartsWith('#'));

    private static string StripMarkup(string line) => line.Trim().Trim('#', '*', '_', ' ').Trim();

    private static string StripBullet(string line)
    {
        var text = line.Trim();
        foreach (var bullet in Bullets)
        {
            if (text.StartsWith(bullet, StringComparison.Ordinal) && (bullet != "-" || text.Length > 1 && !char.IsAsciiDigit(text[1])))
                return text[bullet.Length..].TrimStart();
        }

        return text;
    }

    private static bool StartsWithAmount(string line)
    {
        var text = StripBullet(line);
        return text.Length > 0 && (char.IsAsciiDigit(text[0]) || "¼½¾⅓⅔⅛⅜⅝⅞".Contains(text[0], StringComparison.Ordinal));
    }

    // Removes a number at the start of a step: "1.", "2)", "3:", "Stap 4:" and "Step 5".
    private static string StripStepNumber(string line)
    {
        var text = StripBullet(line);
        var index = 0;
        foreach (var word in new[] { "stap ", "step " })
        {
            if (text.StartsWith(word, StringComparison.OrdinalIgnoreCase))
                index = word.Length;
        }

        var digitsStart = index;
        while (index < text.Length && char.IsAsciiDigit(text[index]))
            index++;
        if (index == digitsStart)
            return text;

        if (index < text.Length && text[index] is '.' or ')' or ':')
            index++;
        else if (digitsStart == 0)
            return text;

        var rest = text[index..].TrimStart();
        return rest.Length > 0 ? rest : text;
    }

    // "4 personen", "serves 4", "Voor 6 porties": a short line with a number and a word for people.
    private static bool TryYield(string line, out int amount)
    {
        amount = 0;
        var text = StripMarkup(line).ToLowerInvariant();
        if (text.Length > 50 || !YieldWords.Any(word => text.Contains(word, StringComparison.Ordinal)))
            return false;

        var index = 0;
        while (index < text.Length)
        {
            if (char.IsAsciiDigit(text[index]))
            {
                var end = index;
                while (end < text.Length && char.IsAsciiDigit(text[end]))
                    end++;
                if (end - index <= 4 && int.TryParse(text.AsSpan(index, end - index), out amount) && amount is >= 1 and <= 1000)
                    return true;
                index = end;
            }
            else
            {
                index++;
            }
        }

        amount = 0;
        return false;
    }
}
