using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.Lib.Import;

/// <summary>
/// Reads the schema.org <c>Recipe</c> that most recipe sites put in their page as JSON-LD (a
/// <c>script</c> element of type <c>application/ld+json</c>). Sites write it in many shapes: the
/// recipe as an object, inside <c>@graph</c> or in a top-level array; the yield as text, a number or
/// an array; the steps as text, as <c>HowToStep</c> or in <c>HowToSection</c>. It reads only text:
/// the images of the recipe are never read.
/// </summary>
public static class RecipeJsonLd
{
    private const int MaxDepth = 8;

    // The tags in a text that end a line (or are a space): a break, a paragraph, a list item, a block, a heading or a table cell.
    private static readonly HashSet<string> LineTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "br", "p", "li", "ul", "ol", "div", "section", "h1", "h2", "h3", "h4", "h5", "h6", "tr", "td", "th",
    };

    private static readonly JsonDocumentOptions Options = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
        MaxDepth = 64,
    };

    /// <summary>
    /// Finds the first recipe in the page. <paramref name="link"/> is the address the member gave: it
    /// becomes the source link, and its host name (without "www.") the source name when the page names
    /// no publisher. Returns <see langword="false"/> when the page has no recipe with an ingredient or a step.
    /// </summary>
    public static bool TryRead(string html, string link, out ImportedRecipe recipe)
    {
        recipe = null!;
        foreach (var block in ScriptBlocks(html))
        {
            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(block, Options);
            }
            catch (JsonException)
            {
                continue;
            }

            using (document)
            {
                try
                {
                    var nodes = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                    CollectNodes(document.RootElement, nodes, 0);
                    if (FindRecipe(document.RootElement, 0) is { } found && Read(found, nodes, link) is { } read)
                    {
                        recipe = read;
                        return true;
                    }
                }
                catch (InvalidOperationException)
                {
                    // A broken character escape (\ud800) parses, and throws when the text is read: the block has no recipe.
                }
            }
        }

        return false;
    }

    // The text of each JSON-LD script element, with control characters turned into spaces.
    private static IEnumerable<string> ScriptBlocks(string html)
    {
        var index = 0;
        while (true)
        {
            var open = html.IndexOf("<script", index, StringComparison.OrdinalIgnoreCase);
            if (open < 0)
                yield break;

            var tagEnd = html.IndexOf('>', open);
            if (tagEnd < 0)
                yield break;

            var close = html.IndexOf("</script", tagEnd, StringComparison.OrdinalIgnoreCase);
            if (close < 0)
                yield break;

            var tag = html.AsSpan(open, tagEnd - open);
            if (tag.Contains("ld+json", StringComparison.OrdinalIgnoreCase))
            {
                yield return TextNormalizer.ReplaceControls(html[(tagEnd + 1)..close]);
            }

            index = close;
        }
    }

    private static void CollectNodes(JsonElement element, Dictionary<string, JsonElement> nodes, int depth)
    {
        if (depth > MaxDepth)
            return;

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                if (element.TryGetProperty("@id", out var id) && id.ValueKind == JsonValueKind.String)
                {
                    nodes.TryAdd(id.GetString()!, element);
                }
                foreach (var property in element.EnumerateObject())
                {
                    CollectNodes(property.Value, nodes, depth + 1);
                }
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    CollectNodes(item, nodes, depth + 1);
                }
                break;
        }
    }

    private static JsonElement? FindRecipe(JsonElement element, int depth)
    {
        if (depth > MaxDepth)
            return null;

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                if (IsRecipe(element))
                    return element;
                foreach (var property in element.EnumerateObject())
                {
                    if (FindRecipe(property.Value, depth + 1) is { } inner)
                        return inner;
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    if (FindRecipe(item, depth + 1) is { } inner)
                        return inner;
                }

                break;
        }

        return null;
    }

    private static bool IsRecipe(JsonElement element)
    {
        if (!element.TryGetProperty("@type", out var type))
            return false;

        return type.ValueKind switch
        {
            JsonValueKind.String => IsRecipeType(type.GetString()),
            JsonValueKind.Array => type.EnumerateArray().Any(item => item.ValueKind == JsonValueKind.String && IsRecipeType(item.GetString())),
            _ => false,
        };
    }

    private static bool IsRecipeType(string? type) =>
        type is not null && (type == "Recipe" || type.EndsWith("/Recipe", StringComparison.Ordinal));

    private static ImportedRecipe? Read(JsonElement node, Dictionary<string, JsonElement> nodes, string link)
    {
        var ingredients = new List<ImportedLine>();
        foreach (var property in new[] { "recipeIngredient", "ingredients" })
        {
            if (node.TryGetProperty(property, out var list) && ingredients.Count == 0)
            {
                ingredients.AddRange(Lines(list).Select(line => new ImportedLine(line, null)));
            }
        }

        var steps = new List<string>();
        if (node.TryGetProperty("recipeInstructions", out var instructions))
        {
            AddSteps(instructions, null, steps, 0);
        }

        if (ingredients.Count == 0 && steps.Count == 0)
            return null;

        return new ImportedRecipe(
            Name: node.TryGetProperty("name", out var name) ? Text(name) : "",
            Description: node.TryGetProperty("description", out var description) && Text(description) is { Length: > 0 } text ? text : null,
            YieldAmount: node.TryGetProperty("recipeYield", out var yield) ? Yield(yield) : null,
            ReadyInMinutes: Minutes(node),
            SourceName: Publisher(node, nodes) ?? HostOf(link),
            SourceLink: link,
            ingredients,
            steps,
            Language: node.TryGetProperty("inLanguage", out var language) ? ParseInLanguage(language) : null);
    }

    // The language of "inLanguage": a text ("en-US"), a Language object (its name) or a list of them (the first that is Dutch or English).
    private static string? ParseInLanguage(JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                return RecipeLanguages.FromTag(value.GetString());
            case JsonValueKind.Array:
                return value.EnumerateArray().Select(ParseInLanguage).FirstOrDefault(code => code is not null);
            case JsonValueKind.Object:
                foreach (var property in new[] { "alternateName", "name" })
                {
                    if (value.TryGetProperty(property, out var name) && name.ValueKind == JsonValueKind.String && RecipeLanguages.FromTag(name.GetString()) is { } code)
                        return code;
                }

                return null;
            default:
                return null;
        }
    }

    // The ingredient lines: an array of strings, or one string with a line per ingredient.
    private static IEnumerable<string> Lines(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => SplitLines(value.GetString()!),
        JsonValueKind.Array => value.EnumerateArray().SelectMany(Lines),
        _ => [],
    };

    private static void AddSteps(JsonElement value, string? sectionName, List<string> steps, int depth)
    {
        if (depth > MaxDepth)
            return;

        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                foreach (var line in SplitLines(value.GetString()!))
                {
                    steps.Add(Prefixed(ref sectionName, line));
                }
                break;
            case JsonValueKind.Array:
                foreach (var item in value.EnumerateArray())
                {
                    AddStepsOf(item, ref sectionName, steps, depth);
                }
                break;
            case JsonValueKind.Object:
                AddStepsOf(value, ref sectionName, steps, depth);
                break;
        }
    }

    // A HowToSection (or any object with a list inside) gives its name to its first step; a HowToStep gives its text.
    private static void AddStepsOf(JsonElement item, ref string? sectionName, List<string> steps, int depth)
    {
        if (item.ValueKind == JsonValueKind.String)
        {
            foreach (var line in SplitLines(item.GetString()!))
            {
                steps.Add(Prefixed(ref sectionName, line));
            }
            return;
        }

        if (item.ValueKind != JsonValueKind.Object)
        {
            AddSteps(item, sectionName, steps, depth + 1);
            return;
        }

        if (item.TryGetProperty("itemListElement", out var inner))
        {
            var name = item.TryGetProperty("name", out var sectionText) ? Text(sectionText) : "";
            AddSteps(inner, name.Length > 0 ? name : null, steps, depth + 1);
            return;
        }

        var text = item.TryGetProperty("text", out var textValue) ? Text(textValue)
            : item.TryGetProperty("name", out var nameValue) ? Text(nameValue)
            : "";
        if (text.Length > 0)
        {
            steps.Add(Prefixed(ref sectionName, text));
        }
    }

    private static string Prefixed(ref string? sectionName, string text)
    {
        var result = sectionName is null ? text : $"{sectionName}: {text}";
        sectionName = null;
        return result;
    }

    private static IEnumerable<string> SplitLines(string html) =>
        Clean(html, keepLines: true).Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0);

    private static string Text(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => Clean(value.GetString()!, keepLines: false),
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.Array => value.GetArrayLength() > 0 ? Text(value[0]) : "",
        JsonValueKind.Object => value.TryGetProperty("name", out var name) ? Text(name) : "",
        _ => "",
    };

    // The yield as a number of servings: 4, "4", "4 servings" or ["4", "4 servings"].
    private static int? Yield(JsonElement value)
    {
        var candidates = value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().Select(Text) : [Text(value)];
        foreach (var candidate in candidates)
        {
            var digits = new string(candidate.SkipWhile(character => !char.IsAsciiDigit(character)).TakeWhile(char.IsAsciiDigit).ToArray());
            if (digits.Length is > 0 and <= 4 && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var amount) && amount is >= 1 and <= 1000)
                return amount;
        }

        return null;
    }

    // totalTime, else prepTime plus cookTime, as ISO 8601 durations ("PT1H30M").
    private static int? Minutes(JsonElement node)
    {
        if (node.TryGetProperty("totalTime", out var total) && TryDuration(Text(total), out var all) && all > 0)
            return all;

        var sum = 0;
        foreach (var property in new[] { "prepTime", "cookTime" })
        {
            if (node.TryGetProperty(property, out var part) && TryDuration(Text(part), out var minutes))
            {
                sum += minutes;
            }
        }

        return sum > 0 ? sum : null;
    }

    /// <summary>Reads "PT1H30M", "PT45M" and "P0DT1H" as minutes; seconds are dropped.</summary>
    public static bool TryDuration(string text, out int minutes)
    {
        minutes = 0;
        if (text.Length < 3 || char.ToUpperInvariant(text[0]) != 'P')
            return false;

        long total = 0;
        var afterT = false;
        var number = 0;
        var any = false;
        foreach (var character in text.AsSpan(1))
        {
            if (char.IsAsciiDigit(character))
            {
                number = checked(number * 10 + (character - '0'));
                any = true;
                if (number > 1_000_000)
                    return false;
                continue;
            }

            switch (char.ToUpperInvariant(character))
            {
                case 'T':
                    afterT = true;
                    break;
                case 'W' when !afterT && any:
                    total += number * 7L * 1440;
                    break;
                case 'D' when !afterT && any:
                    total += number * 1440L;
                    break;
                case 'H' when afterT && any:
                    total += number * 60L;
                    break;
                case 'M' when afterT && any:
                    total += number;
                    break;
                case 'S' when afterT && any:
                    break;
                default:
                    return false;
            }

            number = 0;
            any = false;
        }

        // The sum is a long, so a crafted "P426089W" cannot wrap round to a plausible number.
        if (total > int.MaxValue)
            return false;
        minutes = (int)total;
        return true;
    }

    // The publisher's name: a string, an object with a name, or a reference to a node of the page by @id.
    private static string? Publisher(JsonElement node, Dictionary<string, JsonElement> nodes)
    {
        if (!node.TryGetProperty("publisher", out var publisher))
            return null;

        if (publisher.ValueKind == JsonValueKind.Array && publisher.GetArrayLength() > 0)
        {
            publisher = publisher[0];
        }
        if (publisher.ValueKind == JsonValueKind.Object && !publisher.TryGetProperty("name", out _)
            && publisher.TryGetProperty("@id", out var id) && id.ValueKind == JsonValueKind.String
            && nodes.TryGetValue(id.GetString()!, out var referenced))
        {
            publisher = referenced;
        }

        var name = Text(publisher);
        return name.Length > 0 ? name : null;
    }

    /// <summary>Returns the host name of <paramref name="link"/> without "www.", or <see langword="null"/>.</summary>
    public static string? HostOf(string link)
    {
        if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) || uri.Host.Length == 0)
            return null;

        return uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
    }

    // Decodes HTML entities and removes tags; a tag in LineTags ends a line (or is a space).
    private static string Clean(string html, bool keepLines)
    {
        var builder = new StringBuilder(html.Length);
        var index = 0;
        while (index < html.Length)
        {
            if (html[index] == '<')
            {
                var end = html.IndexOf('>', index);
                if (end < 0)
                {
                    // No tag ends after this point: the rest is text. One search, so a text of "<" stays linear.
                    builder.Append(html, index, html.Length - index);
                    break;
                }

                if (end > index)
                {
                    var tag = html.AsSpan(index + 1, end - index - 1).TrimStart('/');
                    var nameEnd = 0;
                    while (nameEnd < tag.Length && char.IsAsciiLetterOrDigit(tag[nameEnd]))
                    {
                        nameEnd++;
                    }
                    if (LineTags.Contains(tag[..nameEnd].ToString()))
                    {
                        // Without lines, a space keeps "Add flour.<br>Stir." from becoming "Add flour.Stir."
                        builder.Append(keepLines ? '\n' : ' ');
                    }

                    index = end + 1;
                    continue;
                }
            }

            builder.Append(html[index]);
            index++;
        }

        var decoded = WebUtility.HtmlDecode(builder.ToString()).Replace(' ', ' ');
        if (keepLines)
            return decoded.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        return string.Join(' ', decoded.Split([' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries));
    }
}
