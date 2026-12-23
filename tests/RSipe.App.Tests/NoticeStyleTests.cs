using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;
using static System.FormattableString;

namespace RSipe.App.Tests;

/// <summary>
/// The notices in the look Ink and yellow (css/app.css): the update banner, the install banner and the import
/// notice are blue with white text in both themes, not the look's own fill. Calm keeps the palette's fill.
/// The override sets --fill and --on-accent on the notice itself, so the notice rules must read those variables.
/// It sits inside @media screen, so on paper the print palette of css/print.css wins, as on main.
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
        // As the browser cascades them: the base block always, the light one over it in light.
        var variables = CssPalette.Variables(AppCss, InkNotice());
        if (!dark)
        {
            foreach (var (name, value) in CssPalette.Variables(AppCss, InkLightNotice()))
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
    public void NoticeRules_UseTheFillVariables()
    {
        foreach (var (css, name) in new[] { (AppCss, "banner-update"), (AppCss, "banner-install"), (NoticesCss, "notice-accent") })
        {
            var rules = NoticeRule().Matches(CssPalette.WithoutComments(css)).Where(match => match.Groups["class"].Value == name).ToList();
            Assert.True(rules.Count == 1, $"the stylesheet has {rules.Count} .{name} rules, expected 1");
            Assert.Contains("color: var(--on-accent)", rules[0].Groups["body"].Value);
            Assert.Contains("background: var(--fill)", rules[0].Groups["body"].Value);
        }
    }

    [Fact]
    public void OnlyTheInkBlocks_SetTheNoticeFill()
    {
        // No rule in either stylesheet that names one of the three classes sets --fill, except the two Ink
        // blocks; Calm and every other look keep the palette's fill.
        var rules = NoticeClassRule().Matches(CssPalette.WithoutComments(AppCss))
            .Concat(NoticeClassRule().Matches(CssPalette.WithoutComments(NoticesCss)))
            .Where(match => FillSetting().IsMatch(match.Groups["body"].Value))
            .ToList();

        Assert.Equal(2, rules.Count);
        Assert.All(rules, match => Assert.StartsWith("html[data-look=\"ink\"]", match.Groups["selector"].Value.Trim()));
    }

    [Fact]
    public void InkOverride_IsScreenOnly()
    {
        // Both Ink blocks sit inside one @media screen block, so in print they do not apply and the notice
        // takes the print palette's inherited fill (css/print.css), as on main.
        var css = CssPalette.WithoutComments(AppCss);
        var blocks = MediaScreenBlock().Matches(css)
            .Where(match => match.Groups["body"].Value.Contains("html[data-look=\"ink\"] :is(.banner-update, .banner-install, .notice-accent)"))
            .ToList();
        Assert.Single(blocks);
        var body = blocks[0].Groups["body"].Value;
        Assert.Contains("html[data-look=\"ink\"][data-theme=\"light\"] :is(.banner-update, .banner-install, .notice-accent)", body);
        Assert.Equal(InkNoticeSelector().Matches(css).Count, InkNoticeSelector().Matches(body).Count);
    }

    private static string ReadSource(string path) =>
        File.ReadAllText(Path.Combine(Repository.Root(), path)).ReplaceLineEndings("\n");

    // The Ink notice override, with the three classes written out: the dark block, and the light one over it.
    // Indented, because the blocks sit inside @media screen.
    [GeneratedRegex(@"(?m)^[ \t]*html\[data-look=""ink""\] :is\(\.banner-update, \.banner-install, \.notice-accent\)\s*\{(?<body>[^}]*)\}")]
    private static partial Regex InkNotice();

    [GeneratedRegex(@"(?m)^[ \t]*html\[data-look=""ink""\]\[data-theme=""light""\] :is\(\.banner-update, \.banner-install, \.notice-accent\)\s*\{(?<body>[^}]*)\}")]
    private static partial Regex InkLightNotice();

    // An @media screen block, up to its closing brace at the start of a line; the braces inside it are indented.
    [GeneratedRegex(@"(?ms)^@media screen \{(?<body>.*?)^\}")]
    private static partial Regex MediaScreenBlock();

    // A selector line of the Ink notice override, dark or light.
    [GeneratedRegex(@"html\[data-look=""ink""\][^\n]*\.notice-accent")]
    private static partial Regex InkNoticeSelector();

    [GeneratedRegex(@"(?m)^\.(?<class>banner-update|banner-install|notice-accent) \{\s*(?<body>[^}]*)\}")]
    private static partial Regex NoticeRule();

    [GeneratedRegex(@"(?m)^(?<selector>[^\n{]*\.(?:banner-update|banner-install|notice-accent)[^\n{]*)\{(?<body>[^}]*)\}")]
    private static partial Regex NoticeClassRule();

    [GeneratedRegex(@"--fill\s*:")]
    private static partial Regex FillSetting();
}
