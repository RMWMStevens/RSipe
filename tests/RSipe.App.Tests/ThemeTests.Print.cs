using System.Text.RegularExpressions;
using static System.FormattableString;

namespace RSipe.App.Tests;

/// <summary>
/// The print palette in the client's css/print.css: it sets the same variables as css/app.css, so it
/// wins in every theme, and its text colours have enough contrast on white paper (WCAG 2.2 AA).
/// </summary>
public sealed partial class ThemeTests
{
    // Foreground, background, minimum. 4.5 for text; 3 for the rules and the edges.
    public static TheoryData<string, string, double> PrintPairs() => new()
    {
        { "text", "bg", 4.5 },
        { "muted", "bg", 4.5 },
        { "draft", "bg", 4.5 },
        { "accent", "bg", 4.5 },
        { "on-accent", "accent", 4.5 },
        { "border", "bg", 3 },
        { "edge", "bg", 3 },
    };

    [Fact]
    public async Task PrintPalette_SetsEveryVariableOfTheDarkPalette()
    {
        var dark = Palette(await GetAsync("/app/css/app.css"), Dark).Keys.ToList();
        var print = PrintPalette(await GetAsync("/app/css/print.css")).Keys.ToList();

        var missing = string.Join(", ", dark.Except(print));
        var extra = string.Join(", ", print.Except(dark));
        Assert.True(missing.Length == 0 && extra.Length == 0, $"Print palette lacks: {missing}. Only in the print palette: {extra}.");
    }

    // Paper is white whatever the variable says, so the contrast pairs hold only if --bg is white.
    [Fact]
    public async Task PrintPalette_BackgroundIsPaperWhite()
    {
        var palette = PrintPalette(await GetAsync("/app/css/print.css"));

        Assert.Equal("#ffffff", palette["bg"]);
    }

    [Theory]
    [MemberData(nameof(PrintPairs))]
    public async Task PrintPair_HasEnoughContrastOnPaper(string foreground, string background, double minimum)
    {
        var palette = PrintPalette(await GetAsync("/app/css/print.css"));

        var ratio = Contrast(Rgb(palette[foreground]), Rgb(palette[background]));

        Assert.True(ratio >= minimum, Invariant($"--{foreground} on --{background} in print: {ratio:0.00}:1, needs {minimum}:1"));
    }

    // Loaded for print only, so it is not on the screen's render path.
    [Fact]
    public async Task PrintStylesheet_IsLinkedForPrintOnly()
    {
        var html = await GetAsync("/app/index.html");

        Assert.Matches(@"<link rel=""stylesheet"" href=""css/print\.css"" media=""print"">", html);
    }

    private static Dictionary<string, string> PrintPalette(string css)
    {
        var block = PrintBlock().Match(Comment().Replace(css, ""));
        Assert.True(block.Success, "css/print.css has no print palette block");

        return Variable().Matches(block.Groups["body"].Value)
            .ToDictionary(match => match.Groups["name"].Value, match => match.Groups["value"].Value.Trim());
    }

    [GeneratedRegex(@"(?m)^:root,\s*:root\[data-theme\]\s*\{(?<body>[^}]*)\}")]
    private static partial Regex PrintBlock();
}
