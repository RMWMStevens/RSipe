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

    /// <summary>The stylesheet without its /* */ comments, for the tests that match rules in it.</summary>
    public static string WithoutComments(string css) => Comment().Replace(css, "");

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
}
