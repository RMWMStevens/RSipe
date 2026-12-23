using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;
using static System.FormattableString;

namespace RSipe.App.Tests;

/// <summary>
/// The notices in the look Ink and yellow (css/app.css): the update banner, the install banner and the import
/// notice are blue with white text in both themes, not the look's own fill. Calm keeps the palette's fill.
/// The override sets --fill and --on-accent on the notice itself, so the notice rules must read those variables.
/// </summary>
public sealed partial class NoticeStyleTests
{
    private static readonly string AppCss = ReadSource("src/RSipe.Client/wwwroot/css/app.css");
    private static readonly string NoticesCss = ReadSource("src/RSipe.Client/wwwroot/css/editor-fields-and-notices.css");

    [Theory]
    [InlineData(true, "#2f6bde")]
    [InlineData(false, "#1b5cc8")]
    public void InkNotice_IsWhiteOnBlue(bool dark, string fill)
    {
        var blocks = NoticeBlocks().Matches(WithoutComments(AppCss)).ToList();
        Assert.True(blocks.Count == 2, $"css/app.css has {blocks.Count} Ink notice blocks, expected 2 (the dark default and the light override)");

        // As the browser cascades them: the base block always, the light one over it in light.
        var variables = Variables(blocks.Single(match => !match.Groups["light"].Success));
        if (!dark)
        {
            foreach (var (name, value) in Variables(blocks.Single(match => match.Groups["light"].Success)))
            {
                variables[name] = value;
            }
        }

        Assert.Equal(fill, variables["fill"]);
        Assert.Equal("#ffffff", variables["on-accent"]);

        var ratio = ThemeTests.Contrast(ThemeTests.Rgb(variables["on-accent"]), ThemeTests.Rgb(variables["fill"]));
        Assert.True(ratio >= 4.5, Invariant($"--on-accent on --fill in Ink {(dark ? "dark" : "light")}: {ratio:0.00}:1, needs 4.5:1"));
    }

    [Fact]
    public void InkNotice_CoversTheUpdateInstallAndImportNotices()
    {
        var selectors = NoticeBlocks().Matches(WithoutComments(AppCss)).Select(match => match.Groups["classes"].Value).Distinct().ToList();

        Assert.Single(selectors);
        foreach (var name in new[] { ".banner-update", ".banner-install", ".notice-accent" })
        {
            Assert.Contains(name, selectors[0]);
        }
    }

    [Fact]
    public void NoticeRules_UseTheFillVariables()
    {
        foreach (var (css, name) in new[] { (AppCss, "banner-update"), (AppCss, "banner-install"), (NoticesCss, "notice-accent") })
        {
            var rules = NoticeRule().Matches(WithoutComments(css)).Where(match => match.Groups["class"].Value == name).ToList();
            Assert.True(rules.Count == 1, $"the stylesheet has {rules.Count} .{name} rules, expected 1");
            Assert.Contains("color: var(--on-accent)", rules[0].Groups["body"].Value);
            Assert.Contains("background: var(--fill)", rules[0].Groups["body"].Value);
        }
    }

    [Fact]
    public void CalmNotice_KeepsThePaletteFill()
    {
        Assert.DoesNotMatch(CalmOverride(), WithoutComments(AppCss));
    }

    private static string ReadSource(string path) =>
        File.ReadAllText(Path.Combine(Repository.Root(), path)).ReplaceLineEndings("\n");

    private static string WithoutComments(string css) => Comment().Replace(css, "");

    private static Dictionary<string, string> Variables(Match block) =>
        Variable().Matches(block.Groups["body"].Value)
            .ToDictionary(match => match.Groups["name"].Value, match => match.Groups["value"].Value.Trim());

    // The Ink notice override: the dark block has no [data-theme="light"], the light one has.
    [GeneratedRegex(@"(?m)^html\[data-look=""ink""\](?<light>\[data-theme=""light""\])? :is\((?<classes>[^)]*)\)\s*\{(?<body>[^}]*)\}")]
    private static partial Regex NoticeBlocks();

    [GeneratedRegex(@"(?m)^\.(?<class>banner-update|banner-install|notice-accent) \{\s*(?<body>[^}]*)\}")]
    private static partial Regex NoticeRule();

    [GeneratedRegex(@"(?m)^html\[data-look=""calm""\][^\n]*:is\([^)]*\.(banner-update|banner-install|notice-accent)")]
    private static partial Regex CalmOverride();

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"--(?<name>[\w-]+):\s*(?<value>[^;]+);")]
    private static partial Regex Variable();
}
