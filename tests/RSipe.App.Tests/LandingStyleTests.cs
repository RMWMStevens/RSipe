using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;
using static System.FormattableString;

namespace RSipe.App.Tests;

/// <summary>
/// The colours of the page at <c>/</c> in css/landing.css: a light palette, a dark one for a dark device,
/// and enough contrast for every pair the page draws (WCAG 2.2 AA).
/// </summary>
public sealed partial class LandingStyleTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Foreground, background, minimum. 4.5 for text, 3 for the icons and the focus ring.
    public static TheoryData<bool, string, string, double> Pairs()
    {
        var pairs = new TheoryData<bool, string, string, double>();
        foreach (var dark in new[] { false, true })
        {
            pairs.Add(dark, "text", "bg", 4.5);
            pairs.Add(dark, "text", "panel", 4.5);
            pairs.Add(dark, "muted", "bg", 4.5);
            pairs.Add(dark, "muted", "panel", 4.5);
            pairs.Add(dark, "accent", "bg", 4.5);
            pairs.Add(dark, "accent", "panel", 4.5);
            pairs.Add(dark, "accent", "selected", 4.5);
            pairs.Add(dark, "accent-hover", "bg", 4.5);
            pairs.Add(dark, "on-fill", "fill", 4.5);
            pairs.Add(dark, "on-fill", "fill-hover", 4.5);
            pairs.Add(dark, "text", "selected", 3);
        }

        return pairs;
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public async Task Pair_HasEnoughContrast(bool dark, string foreground, string background, double minimum)
    {
        var palette = Palette(await StylesheetAsync(), dark);

        var ratio = ThemeTests.Contrast(ThemeTests.Rgb(palette[foreground]), ThemeTests.Rgb(palette[background]));

        Assert.True(ratio >= minimum, Invariant($"--{foreground} on --{background}, dark {dark}: {ratio:0.00}:1, needs {minimum}:1"));
    }

    [Fact]
    public async Task Stylesheet_SetsTheSameVariablesInBothPalettes()
    {
        var css = await StylesheetAsync();

        Assert.Equal(Palette(css, dark: false).Keys.Order(StringComparer.Ordinal), Palette(css, dark: true).Keys.Order(StringComparer.Ordinal));
    }

    private async Task<string> StylesheetAsync() =>
        await factory.CreateClient().GetStringAsync(new Uri("/css/landing.css", UriKind.Relative), Token);

    private static Dictionary<string, string> Palette(string css, bool dark)
    {
        var block = (dark ? DarkBlock() : LightBlock()).Match(css);
        Assert.True(block.Success, "css/landing.css has no such palette block");
        return Variable().Matches(block.Groups["body"].Value)
            .ToDictionary(match => match.Groups["name"].Value, match => match.Groups["value"].Value.Trim());
    }

    [GeneratedRegex(@"--(?<name>[\w-]+):\s*(?<value>[^;]+);")]
    private static partial Regex Variable();

    [GeneratedRegex(@"(?m)^:root\s*\{(?<body>[^}]*)\}")]
    private static partial Regex LightBlock();

    [GeneratedRegex(@"prefers-color-scheme: dark\)\s*\{\s*:root\s*\{(?<body>[^}]*)\}")]
    private static partial Regex DarkBlock();
}
