using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;
using static System.FormattableString;

namespace RSipe.App.Tests;

/// <summary>
/// The two palettes in the client's css/app.css: the light block sets every variable the dark one
/// does, every pair the app draws has enough contrast (WCAG 2.2 AA), and the colours the browser
/// reads outside CSS repeat the palette. Also the print palette in css/print.css: it sets the same
/// variables, so it wins in every theme, and its text colours have enough contrast on white paper.
/// </summary>
public sealed partial class ThemeTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private const string Dark = "dark";
    private const string Light = "light";

    // Set in the dark block only: the light palette keeps the same spiral (docs/features/theme.md).
    private static readonly string[] DarkOnly = ["spiral"];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Theme, foreground, background, minimum. 4.5 for text; 3 for focus rings, edges and the
    // radio button's fill.
    public static TheoryData<string, string, string, double> Pairs()
    {
        var pairs = new TheoryData<string, string, string, double>();
        foreach (var theme in new[] { Dark, Light })
        {
            pairs.Add(theme, "text", "bg", 4.5);
            pairs.Add(theme, "text", "panel", 4.5);
            pairs.Add(theme, "text", "selected", 4.5);
            pairs.Add(theme, "accent", "bg", 4.5);
            pairs.Add(theme, "accent", "panel", 4.5);
            pairs.Add(theme, "accent-hover", "bg", 4.5);
            pairs.Add(theme, "muted", "bg", 4.5);
            pairs.Add(theme, "muted", "panel", 4.5);
            pairs.Add(theme, "muted", "selected", 4.5);
            pairs.Add(theme, "on-accent", "accent", 4.5);
            pairs.Add(theme, "warning", "warning-bg", 4.5);

            // Fields in a card and the open ingredient form.
            pairs.Add(theme, "text", "field", 4.5);
            pairs.Add(theme, "muted", "field", 4.5);
            pairs.Add(theme, "accent", "field", 4.5);

            // A recipe card under the mouse, and the suggestion list with its "+ New ingredient".
            pairs.Add(theme, "text", "border", 4.5);
            pairs.Add(theme, "muted", "border", 4.5);
            pairs.Add(theme, "draft", "border", 4.5);
            pairs.Add(theme, "accent-hover", "border", 4.5);
            pairs.Add(theme, "accent-hover", "selected", 4.5);

            // The "Draft" badge, field errors and "Delete".
            pairs.Add(theme, "draft", "bg", 4.5);
            pairs.Add(theme, "draft", "panel", 4.5);
            pairs.Add(theme, "danger", "bg", 4.5);
            pairs.Add(theme, "danger", "panel", 4.5);
            pairs.Add(theme, "danger", "field", 4.5);
            pairs.Add(theme, "on-danger", "danger", 4.5);

            // The Save button for a moment after a save: its text on its fill, and the fill (its edge) on the page and in a card.
            pairs.Add(theme, "on-success", "success", 4.5);
            pairs.Add(theme, "success", "bg", 3);
            pairs.Add(theme, "success", "panel", 3);

            // A word a variation swapped into a step, in a step card (--panel), on the page (--bg), and in the editor's cards (--field).
            pairs.Add(theme, "swap", "bg", 4.5);
            pairs.Add(theme, "swap", "panel", 4.5);
            pairs.Add(theme, "swap", "field", 4.5);
            pairs.Add(theme, "swap", "selected", 4.5);

            // The icon of a variation's code: on the page, in the editor's variation card (--panel) and its change rows (--field), and in a picked chip (--selected).
            foreach (var code in new[] { "code-green", "code-orange", "code-yellow", "code-purple" })
            {
                pairs.Add(theme, code, "bg", 4.5);
                pairs.Add(theme, code, "panel", 4.5);
                pairs.Add(theme, code, "field", 4.5);
                pairs.Add(theme, code, "selected", 4.5);
            }

            pairs.Add(theme, "accent", "selected", 3);
            pairs.Add(theme, "focus", "bg", 3);
            pairs.Add(theme, "focus", "panel", 3);
            pairs.Add(theme, "focus", "field", 3);
            pairs.Add(theme, "focus", "selected", 3);
            pairs.Add(theme, "focus", "warning-bg", 3);
            pairs.Add(theme, "edge", "bg", 3);
            pairs.Add(theme, "edge", "panel", 3);
            pairs.Add(theme, "edge", "field", 3);
        }

        return pairs;
    }

    [Fact]
    public async Task LightPalette_SetsEveryVariableOfTheDarkPalette()
    {
        var css = await GetAsync("/app/css/app.css");

        var dark = Palette(css, Dark).Keys.Except(DarkOnly).ToList();
        var light = Palette(css, Light).Keys.ToList();

        var missing = string.Join(", ", dark.Except(light));
        var extra = string.Join(", ", light.Except(dark));
        Assert.True(missing.Length == 0 && extra.Length == 0, $"Light palette lacks: {missing}. Only in the light palette: {extra}.");
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public async Task Pair_HasEnoughContrast(string theme, string foreground, string background, double minimum)
    {
        var palette = Palette(await GetAsync("/app/css/app.css"), theme);

        var ratio = Contrast(Rgb(palette[foreground]), Rgb(palette[background]));

        Assert.True(ratio >= minimum, Invariant($"--{foreground} on --{background} in {theme}: {ratio:0.00}:1, needs {minimum}:1"));
    }

    // Under "reduce motion", the start caption ("Preparing…" or "Updating…") pulses in --text down to --pulse-faintest.
    [Theory]
    [InlineData(Dark)]
    [InlineData(Light)]
    public async Task PulsingCaption_AtItsFaintest_HasEnoughContrast(string theme)
    {
        var palette = Palette(await GetAsync("/app/css/app.css"), theme);
        var opacity = double.Parse(palette["pulse-faintest"], CultureInfo.InvariantCulture);
        var background = Rgb(palette["bg"]);

        var ratio = Contrast(Drawn(Rgb(palette["text"]), background, opacity), background);
        Assert.True(ratio >= 4.5, Invariant($"\"Preparing…\" at its faintest in {theme}: {ratio:0.00}:1"));
    }

    // The spiral in the start animation is drawn on the sauce in both palettes: --spiral at the path's
    // opacity over the sauce's fill in index.html. Without this check, a palette change can fade it into the sauce.
    [Fact]
    public async Task Spiral_AsDrawnOnTheSauce_HasEnoughContrast()
    {
        var spiral = Rgb(Palette(await GetAsync("/app/css/app.css"), Dark)["spiral"]);
        var html = await GetAsync("/app/index.html");
        var sauceMatch = SauceFill().Match(html);
        var opacityMatch = SpiralOpacity().Match(html);
        Assert.True(sauceMatch.Success, "index.html has no circle with a fill right after the pan's inside (the sauce)");
        Assert.True(opacityMatch.Success, "index.html has no .start-spiral path with an opacity");
        var sauce = Rgb(sauceMatch.Groups["colour"].Value);
        var opacity = double.Parse(opacityMatch.Groups["opacity"].Value, CultureInfo.InvariantCulture);

        var ratio = Contrast(Drawn(spiral, sauce, opacity), sauce);
        Assert.True(ratio >= 3, Invariant($"The spiral on the sauce: {ratio:0.00}:1, needs 3:1"));
    }

    // The status bar takes theme-color: index.html holds the dark --panel, js/app.js sets either.
    // The manifest holds the dark --panel and --bg.
    [Fact]
    public async Task ColoursOutsideCss_RepeatThePalette()
    {
        var css = await GetAsync("/app/css/app.css");
        var dark = Palette(css, Dark);
        var light = Palette(css, Light);
        var html = await GetAsync("/app/index.html");
        var script = await GetAsync("/app/js/app.js");
        using var manifest = JsonDocument.Parse(await GetAsync("/app/manifest.webmanifest"));

        Assert.Equal(dark["panel"], ThemeColorMeta().Match(html).Groups["colour"].Value);
        Assert.Equal(dark["panel"], ThemeColorInScript(Dark).Match(script).Groups["colour"].Value);
        Assert.Equal(light["panel"], ThemeColorInScript(Light).Match(script).Groups["colour"].Value);
        Assert.Equal(dark["panel"], manifest.RootElement.GetProperty("theme_color").GetString());
        Assert.Equal(dark["bg"], manifest.RootElement.GetProperty("background_color").GetString());
    }

    // Print: foreground, background, minimum. 4.5 for text; 3 for the rules and the edges. No pair with
    // --on-accent or --on-danger: they are text on a background, and paper prints none.
    public static TheoryData<string, string, double> PrintPairs() => new()
    {
        { "text", "bg", 4.5 },
        { "muted", "bg", 4.5 },
        { "draft", "bg", 4.5 },
        { "accent", "bg", 4.5 },
        { "danger", "bg", 4.5 },
        { "warning", "bg", 4.5 },
        { "border", "bg", 3 },
        { "edge", "bg", 3 },
    };

    [Fact]
    public async Task PrintPalette_SetsEveryVariableOfTheDarkPalette()
    {
        var dark = Palette(await GetAsync("/app/css/app.css"), Dark).Keys.ToList();
        var print = await PrintPaletteAsync();

        var missing = string.Join(", ", dark.Except(print.Keys));
        var extra = string.Join(", ", print.Keys.Except(dark));
        Assert.True(missing.Length == 0 && extra.Length == 0, $"Print palette lacks: {missing}. Only in the print palette: {extra}.");
    }

    // Paper is white whatever the variable says, so the contrast pairs hold only if --bg is white.
    [Fact]
    public async Task PrintPalette_BackgroundIsPaperWhite()
    {
        Assert.Equal("#ffffff", (await PrintPaletteAsync())["bg"]);
    }

    [Theory]
    [MemberData(nameof(PrintPairs))]
    public async Task PrintPair_HasEnoughContrastOnPaper(string foreground, string background, double minimum)
    {
        var palette = await PrintPaletteAsync();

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

    private async Task<string> GetAsync(string path) =>
        await factory.CreateClient().GetStringAsync(new Uri(path, UriKind.Relative), Token);

    // The variables of one palette's block, without comments: name without "--", value as written.
    private static Dictionary<string, string> Palette(string css, string theme) =>
        Variables(css, theme == Dark ? DarkBlock() : LightBlock(), $"css/app.css has no {theme} palette block");

    private async Task<Dictionary<string, string>> PrintPaletteAsync() =>
        Variables(await GetAsync("/app/css/print.css"), PrintBlock(), "css/print.css has no print palette block");

    private static Dictionary<string, string> Variables(string css, Regex blockPattern, string missingMessage)
    {
        var block = blockPattern.Match(Comment().Replace(css, ""));
        Assert.True(block.Success, missingMessage);

        return Variable().Matches(block.Groups["body"].Value)
            .ToDictionary(match => match.Groups["name"].Value, match => match.Groups["value"].Value.Trim());
    }

    private static Regex ThemeColorInScript(string theme) =>
        new($@"themeColors = \{{[^}}]*\b{theme}: '(?<colour>#[0-9a-f]{{6}})'", RegexOptions.CultureInvariant);

    internal static double[] Rgb(string hex)
    {
        Assert.Matches("^#[0-9a-f]{6}$", hex);
        return [.. Enumerable.Range(0, 3).Select(i => (double)Convert.ToInt32(hex.Substring(1 + 2 * i, 2), 16))];
    }

    // As a browser draws it: a colour at this opacity over a background, rounded.
    private static double[] Drawn(double[] colour, double[] background, double opacity) =>
        [.. colour.Zip(background, (front, back) => Math.Round(front * opacity + back * (1 - opacity)))];

    // WCAG 2.x relative luminance and contrast ratio.
    internal static double Contrast(double[] first, double[] second)
    {
        var (a, b) = (Luminance(first), Luminance(second));
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(double[] rgb)
    {
        var linear = rgb.Select(channel =>
        {
            var s = channel / 255;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }).ToArray();
        return 0.2126 * linear[0] + 0.7152 * linear[1] + 0.0722 * linear[2];
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"(?m)^:root\s*\{(?<body>[^}]*)\}")]
    private static partial Regex DarkBlock();

    [GeneratedRegex(@"(?m)^:root\[data-theme=""light""\]\s*\{(?<body>[^}]*)\}")]
    private static partial Regex LightBlock();

    [GeneratedRegex(@"(?m)^:root,\s*:root\[data-theme\]\s*\{(?<body>[^}]*)\}")]
    private static partial Regex PrintBlock();

    [GeneratedRegex(@"--(?<name>[\w-]+):\s*(?<value>[^;]+);")]
    private static partial Regex Variable();

    // The sauce is the circle with its own fill right after the pan's inside; the spiral is the path with
    // class start-spiral.
    [GeneratedRegex(@"class=""start-pan-inside""/>\s*<circle [^>]*\bfill=""(?<colour>#[0-9a-f]{6})""")]
    private static partial Regex SauceFill();

    [GeneratedRegex(@"class=""start-spiral""[^>]*\sopacity=""(?<opacity>[\d.]+)""")]
    private static partial Regex SpiralOpacity();

    [GeneratedRegex(@"<meta name=""theme-color"" content=""(?<colour>#[0-9a-f]{6})"">")]
    private static partial Regex ThemeColorMeta();
}
