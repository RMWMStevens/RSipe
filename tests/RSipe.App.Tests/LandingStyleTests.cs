using RSipe.App.Tests.Support;
using static System.FormattableString;

namespace RSipe.App.Tests;

/// <summary>
/// The colours of the page at <c>/</c> in css/landing.css: a light palette, a dark one for a dark device,
/// and enough contrast for every pair the page draws (WCAG 2.2 AA).
/// </summary>
public sealed class LandingStyleTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Foreground and background of each text and icon. 4.5:1 is the minimum for text.
    public static TheoryData<bool, string, string> Pairs()
    {
        var pairs = new TheoryData<bool, string, string>();
        foreach (var dark in new[] { false, true })
        {
            pairs.Add(dark, "text", "bg");
            pairs.Add(dark, "text", "panel");
            pairs.Add(dark, "text", "selected");
            pairs.Add(dark, "muted", "bg");
            pairs.Add(dark, "muted", "panel");
            pairs.Add(dark, "error", "panel");
            pairs.Add(dark, "error", "bg");
            pairs.Add(dark, "accent", "bg");
            pairs.Add(dark, "accent", "panel");
            pairs.Add(dark, "accent", "selected");
            pairs.Add(dark, "brand", "bg");
            pairs.Add(dark, "brand", "panel");
            pairs.Add(dark, "accent-hover", "bg");
            pairs.Add(dark, "on-fill", "fill");
            pairs.Add(dark, "on-fill", "fill-hover");
        }

        return pairs;
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public async Task Pair_HasEnoughContrast(bool dark, string foreground, string background)
    {
        var palette = Palette(await StylesheetAsync(), dark);

        var ratio = ThemeTests.Contrast(ThemeTests.Rgb(palette[foreground]), ThemeTests.Rgb(palette[background]));

        Assert.True(ratio >= 4.5, Invariant($"--{foreground} on --{background}, dark {dark}: {ratio:0.00}:1, needs 4.5:1"));
    }

    // The name next to the logo is blue: --brand, whose contrast the pairs above check.
    [Fact]
    public async Task Name_NextToTheLogo_UsesTheBrand()
    {
        var css = await StylesheetAsync();

        Assert.Matches(@"(?m)^header h1 \{\s*color: var\(--brand\);", css);
    }

    // The outlined button ("Already installed?" with "Open RSipe"): its text needs 4.5:1, its edge 3:1 (WCAG 2.2 AA).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OutlinedButton_TextAndEdge_HaveEnoughContrast(bool dark)
    {
        var css = await StylesheetAsync();
        var palette = Palette(css, dark);

        var rule = css[css.IndexOf("\n.button-outline {", StringComparison.Ordinal)..];
        rule = rule[..rule.IndexOf('}', StringComparison.Ordinal)];
        var foreground = rule.Split("color: var(--")[1].Split(')')[0];
        var edge = rule.Split("border: 2px solid var(--")[1].Split(')')[0];

        foreach (var background in new[] { "bg", "panel" })
        {
            var text = ThemeTests.Contrast(ThemeTests.Rgb(palette[foreground]), ThemeTests.Rgb(palette[background]));
            Assert.True(text >= 4.5, Invariant($"--{foreground} on --{background}, dark {dark}: {text:0.00}:1, needs 4.5:1"));
            var outline = ThemeTests.Contrast(ThemeTests.Rgb(palette[edge]), ThemeTests.Rgb(palette[background]));
            Assert.True(outline >= 3, Invariant($"the edge --{edge} on --{background}, dark {dark}: {outline:0.00}:1, needs 3:1"));
        }
    }

    [Fact]
    public async Task Stylesheet_SetsTheSameVariablesInBothPalettes()
    {
        var css = await StylesheetAsync();

        Assert.Equal(Palette(css, dark: false).Keys.Order(StringComparer.Ordinal), Palette(css, dark: true).Keys.Order(StringComparer.Ordinal));
    }

    private async Task<string> StylesheetAsync() =>
        await factory.CreateClient().GetStringAsync(new Uri("/css/landing.css", UriKind.Relative), Token);

    private static Dictionary<string, string> Palette(string css, bool dark) =>
        CssPalette.Variables(css, dark ? CssPalette.MediaDark() : CssPalette.Root());
}
