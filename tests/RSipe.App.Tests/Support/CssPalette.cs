using System.Text.RegularExpressions;

namespace RSipe.App.Tests.Support;

/// <summary>Reads the variables of one palette block of a stylesheet, for the tests that compare copies of the app's colours.</summary>
internal static partial class CssPalette
{
    /// <summary>Returns the variables of the block that matches: name without "--", value as written.</summary>
    public static Dictionary<string, string> Variables(string css, Regex blockPattern)
    {
        var block = blockPattern.Match(Comment().Replace(css, ""));
        Assert.True(block.Success, "The stylesheet has no such palette block");
        return Variable().Matches(block.Groups["body"].Value)
            .ToDictionary(match => match.Groups["name"].Value, match => match.Groups["value"].Value.Trim());
    }

    // The first :root block, also an indented one: the light palette in share.css and the fallback page, the dark one in app.css.
    [GeneratedRegex(@"(?m)^\s*:root\s*\{(?<body>[^}]*)\}")]
    public static partial Regex Root();

    // The dark palette of share.css and the fallback page.
    [GeneratedRegex(@"prefers-color-scheme: dark\)\s*\{\s*:root\s*\{(?<body>[^}]*)\}")]
    public static partial Regex MediaDark();

    // The light palette of app.css.
    [GeneratedRegex(@"(?m)^:root\[data-theme=""light""\]\s*\{(?<body>[^}]*)\}")]
    public static partial Regex AppLight();

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"--(?<name>[\w-]+):\s*(?<value>[^;]+);")]
    private static partial Regex Variable();

    /// <summary>Returns the rules (selector, body) inside the <c>@media</c> blocks whose query holds <paramref name="media"/>.</summary>
    public static List<(string Selector, string Body)> RulesInMedia(string css, string media)
    {
        var text = Comment().Replace(css, "");
        var rules = new List<(string, string)>();
        foreach (Match block in MediaBlock().Matches(text))
        {
            if (!block.Groups["query"].Value.Contains(media, StringComparison.OrdinalIgnoreCase))
                continue;

            var body = BlockBody(text, block.Index + block.Length - 1);
            foreach (Match rule in Rule().Matches(body))
            {
                rules.Add((rule.Groups["selector"].Value.Trim(), rule.Groups["body"].Value.Trim()));
            }
        }

        return rules;
    }

    // The body of the block that opens at <paramref name="openBrace"/>, by counting braces. Empty when the braces never close.
    private static string BlockBody(string css, int openBrace)
    {
        var depth = 0;
        for (var index = openBrace; index < css.Length; index++)
        {
            if (css[index] == '{')
            {
                depth++;
            }
            else if (css[index] == '}' && --depth == 0)
            {
                return css[(openBrace + 1)..index];
            }
        }

        return string.Empty;
    }

    [GeneratedRegex(@"@media(?<query>[^{]*)\{")]
    private static partial Regex MediaBlock();

    [GeneratedRegex(@"(?<selector>[^{}]+)\{(?<body>[^{}]*)\}")]
    private static partial Regex Rule();
}
