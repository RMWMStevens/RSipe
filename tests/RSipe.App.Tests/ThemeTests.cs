using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;
using static System.FormattableString;

namespace RSipe.App.Tests;

/// <summary>
/// The palettes in the client's css/app.css: two looks, each dark and light, each with its accent colours. Each of the
/// 16 is built as the browser's cascade builds it, and every pair the app draws has enough contrast (WCAG 2.2 AA) in
/// each. The colours the browser reads outside CSS repeat the palettes. Also the print palette in css/print.css: it
/// sets the same variables, so it wins over every palette, and its text colours have enough contrast on white paper.
/// </summary>
public sealed partial class ThemeTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private const string Dark = "dark";
    private const string Light = "light";
    private const string Calm = "calm";
    private const string Ink = "ink";

    private static readonly string[] Looks = [Calm, Ink];
    private static readonly string[] Themes = [Dark, Light];

    // The accents each look offers, its own first: as in js/app.js. The look's own has no block in the CSS.
    private static readonly Dictionary<string, string[]> Accents = new()
    {
        [Calm] = ["blue", "green", "plum", "graphite"],
        [Ink] = ["yellow", "blue", "green", "plum"],
    };

    // Set in Calm's dark block only: every palette keeps the same spiral (docs/features/palettes.md).
    private static readonly string[] DarkOnly = ["spiral"];

    // Foreground, background, minimum. 4.5 for text; 3 for focus rings, edges and the fill of a control.
    private static readonly (string Foreground, string Background, double Minimum)[] Pairs = BuildPairs();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static TheoryData<string, string, string> Palettes()
    {
        var palettes = new TheoryData<string, string, string>();
        foreach (var look in Looks)
        {
            foreach (var theme in Themes)
            {
                foreach (var accent in Accents[look])
                {
                    palettes.Add(look, theme, accent);
                }
            }
        }

        return palettes;
    }

    // css/print.css wins over every palette, and the cascade Palette() builds holds, only while each selector has one of
    // these forms, with the look and the accent inside :where.
    [Fact]
    public async Task PaletteSelectors_AreNoMoreSpecificThanTheLightOne()
    {
        var selectors = (await BlocksAsync()).Select(block => block.Selector).ToList();

        Assert.All(selectors, selector => Assert.Matches(AllowedSelector(), selector));
    }

    // Accents is a copy: an accent with a block in the CSS but not there would get no contrast check.
    [Fact]
    public async Task AccentBlocks_AreThoseOfAccents()
    {
        var expected = from look in Looks
                       from theme in Themes
                       from accent in Accents[look].Skip(1)
                       select Selector(look, theme, accent);

        var actual = (await BlocksAsync())
            .Select(block => block.Selector)
            .Where(selector => selector.Contains("[data-accent=", StringComparison.Ordinal));

        Assert.Equal(expected.Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task DarkPalettes_ComeBeforeTheLightOnes()
    {
        var light = (await BlocksAsync()).Where(block => block.Variables.Count > 0).Select(block => IsLight(block.Selector)).ToList();

        Assert.Equal(light.Order(), light);
    }

    [Fact]
    public async Task LightPalette_SetsEveryVariableOfTheDarkPalette()
    {
        var blocks = await BlocksAsync();

        var dark = Block(blocks, Selector(null, Dark, null)).Keys.Except(DarkOnly).ToList();
        var light = Block(blocks, Selector(null, Light, null)).Keys.ToList();

        var missing = string.Join(", ", dark.Except(light));
        var extra = string.Join(", ", light.Except(dark));
        Assert.True(missing.Length == 0 && extra.Length == 0, $"Light palette lacks: {missing}. Only in the light palette: {extra}.");
    }

    // A variable Ink's light block misses would show Calm's light value.
    [Fact]
    public async Task InkLightPalette_SetsEveryVariableOfTheInkDarkPalette()
    {
        var blocks = await BlocksAsync();

        var missing = string.Join(", ", Block(blocks, Selector(Ink, Dark, null)).Keys.Except(Block(blocks, Selector(Ink, Light, null)).Keys));

        Assert.True(missing.Length == 0, $"Ink's light palette lacks: {missing}.");
    }

    [Theory]
    [MemberData(nameof(Palettes))]
    public async Task Palette_HasEnoughContrast(string look, string theme, string accent)
    {
        var palette = Palette(await BlocksAsync(), look, theme, accent);

        var failures = Pairs
            .Select(pair => (pair, Ratio: Contrast(Rgb(palette[pair.Foreground]), Rgb(palette[pair.Background]))))
            .Where(result => result.Ratio < result.pair.Minimum)
            .Select(result => Invariant($"--{result.pair.Foreground} on --{result.pair.Background}: {result.Ratio:0.00}:1, needs {result.pair.Minimum}:1"))
            .ToList();

        Assert.True(failures.Count == 0, $"{look}, {theme}, {accent}: {string.Join("; ", failures)}");
    }

    // The name "RSipe" in the top bar takes --brand, the blue of before the Ink and yellow style, so it is
    // blue in both looks and whatever accent is picked (--brand is set once per theme, not per look).
    [Fact]
    public async Task AppTitle_TakesTheBrandBlue()
    {
        var css = Comment().Replace(await GetAsync("/app/css/app.css"), "");
        var rule = AppTitleRule().Match(css);

        Assert.True(rule.Success, "css/app.css has no .app-title rule");
        Assert.Contains("color: var(--brand)", rule.Groups["body"].Value);
    }

    // Under "reduce motion", the start caption ("Preparing…" or "Updating…") pulses in --text down to --pulse-faintest.
    [Theory]
    [MemberData(nameof(Palettes))]
    public async Task PulsingCaption_AtItsFaintest_HasEnoughContrast(string look, string theme, string accent)
    {
        var palette = Palette(await BlocksAsync(), look, theme, accent);
        var opacity = double.Parse(palette["pulse-faintest"], CultureInfo.InvariantCulture);
        var background = Rgb(palette["bg"]);

        var ratio = Contrast(Drawn(Rgb(palette["text"]), background, opacity), background);
        Assert.True(ratio >= 4.5, Invariant($"\"Preparing…\" at its faintest in {look}, {theme}: {ratio:0.00}:1"));
    }

    // The spiral in the start animation is drawn on the sauce in every palette: --spiral at the path's
    // opacity over the sauce's fill in index.html. Without this check, a palette change can fade it into the sauce.
    [Fact]
    public async Task Spiral_AsDrawnOnTheSauce_HasEnoughContrast()
    {
        var spiral = Rgb(Block(await BlocksAsync(), Selector(null, Dark, null))["spiral"]);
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

    // The Settings page's accent samples repeat palette colours in css/menus-and-settings.css: the --fill of the accent,
    // and in Ink the dark palette's in both themes.
    [Theory]
    [MemberData(nameof(Palettes))]
    public async Task AccentSample_RepeatsThePaletteFill(string look, string theme, string accent)
    {
        var fill = Palette(await BlocksAsync(), look, look == Ink ? Dark : theme, accent)["fill"];
        var css = Comment().Replace(await GetAsync("/app/css/menus-and-settings.css"), "");

        // The rules that match, as the cascade takes them: one with a :root[...] in front beats one without, then the later one.
        var sample = SwatchRule().Matches(css)
            .Where(rule => rule.Groups["accent"].Value == accent
                && (!rule.Groups["name"].Success || rule.Groups["value"].Value == (rule.Groups["name"].Value == "theme" ? theme : look)))
            .OrderBy(rule => rule.Groups["name"].Success)
            .Last();

        Assert.Equal(fill, sample.Groups["colour"].Value);
    }

    // The status bar takes theme-color, the colour of the page and the top bar: index.html holds Calm's dark --bg,
    // js/app.js sets the one of each look and theme. The manifest holds Calm's dark --bg.
    [Fact]
    public async Task ColoursOutsideCss_RepeatThePalette()
    {
        var blocks = await BlocksAsync();
        var html = await GetAsync("/app/index.html");
        var script = await GetAsync("/app/js/app.js");
        using var manifest = JsonDocument.Parse(await GetAsync("/app/manifest.webmanifest"));
        var calmDark = Palette(blocks, Calm, Dark, Accents[Calm][0])["bg"];

        Assert.Equal(calmDark, ThemeColorMeta().Match(html).Groups["colour"].Value);
        foreach (var look in Looks)
        {
            foreach (var theme in Themes)
            {
                Assert.Equal(Palette(blocks, look, theme, Accents[look][0])["bg"], ThemeColorInScript(look, theme).Match(script).Groups["colour"].Value);
            }
        }

        Assert.Equal(calmDark, manifest.RootElement.GetProperty("theme_color").GetString());
        Assert.Equal(calmDark, manifest.RootElement.GetProperty("background_color").GetString());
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
        { "on-soft", "bg", 4.5 },
        { "border", "bg", 3 },
        { "edge", "bg", 3 },
    };

    [Fact]
    public async Task PrintPalette_SetsEveryVariableOfTheDarkPalette()
    {
        var dark = Block(await BlocksAsync(), Selector(null, Dark, null)).Keys.ToList();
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

    // html[data-text] is as specific as the screen's text size rules, and comes later.
    [Fact]
    public async Task PrintFontSize_WinsOverThePickedTextSize()
    {
        var print = Comment().Replace(await GetAsync("/app/css/print.css"), "");

        Assert.Matches(@"(?m)^html,\s*html\[data-text\]\s*\{\s*font-size: 10pt;", print);
    }

    // Loaded for print only, so it is not on the screen's render path.
    [Fact]
    public async Task PrintStylesheet_IsLinkedForPrintOnly()
    {
        var html = await GetAsync("/app/index.html");

        Assert.Matches(@"<link rel=""stylesheet"" href=""css/print\.css"" media=""print"">", html);
    }

    private static (string, string, double)[] BuildPairs()
    {
        var pairs = new List<(string, string, double)>
        {
            ("text", "bg", 4.5),
            ("text", "panel", 4.5),
            ("text", "selected", 4.5),
            ("text", "soft", 4.5),
            ("accent", "bg", 4.5),
            ("accent", "panel", 4.5),
            ("accent", "selected", 4.5),
            ("accent", "soft", 4.5),
            ("accent-hover", "bg", 4.5),

            // The name "RSipe" next to the logo, on the top bar's background, in every look and accent.
            ("brand", "bg", 4.5),

            ("muted", "bg", 4.5),
            ("muted", "panel", 4.5),
            ("muted", "selected", 4.5),
            ("muted", "soft", 4.5),
            ("warning", "warning-bg", 4.5),

            // A filled button: its text, and its fill on the page, in a card and on the language switch's pill (--field).
            // Never a control's fill on --soft or --selected: dark Calm's is under 3:1 there.
            ("on-accent", "fill", 4.5),
            ("fill", "bg", 3),
            ("fill", "panel", 3),
            ("fill", "field", 3),

            // A soft button or chip.
            ("on-soft", "soft", 4.5),

            // Fields in a card and the open ingredient form.
            ("text", "field", 4.5),
            ("muted", "field", 4.5),
            ("accent", "field", 4.5),

            // A recipe card under the mouse, and the suggestion list with its "+ New ingredient".
            ("text", "border", 4.5),
            ("muted", "border", 4.5),
            ("draft", "border", 4.5),
            ("accent-hover", "border", 4.5),
            ("accent-hover", "selected", 4.5),

            // The food rules mark on a recipe card under the mouse, and the hint in the open ingredient form.
            ("danger", "border", 4.5),
            ("swap", "border", 4.5),
            ("draft", "field", 4.5),

            // The "Check this line" mark and hint (--draft), field errors and "Delete". The "Draft" badge is --warning on --warning-bg.
            ("draft", "bg", 4.5),
            ("draft", "panel", 4.5),
            ("danger", "bg", 4.5),
            ("danger", "panel", 4.5),
            ("danger", "field", 4.5),
            ("danger", "danger-soft", 4.5),
            ("on-danger", "danger", 4.5),

            // The Save button for a moment after a save: its text on its fill, and the fill (its edge) on the page and in a card.
            ("on-success", "success", 4.5),
            ("success", "bg", 3),
            ("success", "panel", 3),

            // A word a variation swapped into a step, in a step card (--panel), on the page (--bg), and in the editor's cards (--field).
            ("swap", "bg", 4.5),
            ("swap", "panel", 4.5),
            ("swap", "field", 4.5),
            ("swap", "selected", 4.5),

            ("focus", "bg", 3),
            ("focus", "panel", 3),
            ("focus", "field", 3),
            ("focus", "selected", 3),
            ("focus", "warning-bg", 3),
            ("edge", "bg", 3),
            ("edge", "panel", 3),
            ("edge", "field", 3),
        };

        // The icon of a variation's code: on the page, in the editor's variation card (--panel) and its change rows (--field), and in a picked chip (--selected).
        foreach (var code in new[] { "code-green", "code-orange", "code-yellow", "code-purple" })
        {
            pairs.AddRange([(code, "bg", 4.5), (code, "panel", 4.5), (code, "field", 4.5), (code, "selected", 4.5)]);
        }

        return [.. pairs];
    }

    private async Task<string> GetAsync(string path) =>
        await factory.CreateClient().GetStringAsync(new Uri(path, UriKind.Relative), Token);

    // Every block of css/app.css whose selector starts with :root, in file order, with its colour variables: name
    // without "--", value as written. The size variables (corners, text, icon lines) are not part of a palette.
    private async Task<List<(string Selector, Dictionary<string, string> Variables)>> BlocksAsync()
    {
        var css = Comment().Replace(await GetAsync("/app/css/app.css"), "");

        return [.. RootRule().Matches(css).Select(match => (match.Groups["selector"].Value, ColourVariables(match.Groups["body"].Value)))];
    }

    private static Dictionary<string, string> ColourVariables(string body) =>
        Variable().Matches(body)
            .Where(match => !SizeName().IsMatch(match.Groups["name"].Value))
            .ToDictionary(match => match.Groups["name"].Value, match => match.Groups["value"].Value.Trim());

    private static bool IsLight(string selector) => selector.Contains("[data-theme=\"light\"]", StringComparison.Ordinal);

    private static string Selector(string? look, string theme, string? accent)
    {
        var themePart = theme == Light ? "[data-theme=\"light\"]" : "";
        var accentPart = accent is null ? "" : $"[data-accent=\"{accent}\"]";
        var lookPart = look is null ? "" : $":where([data-look=\"{look}\"]{accentPart})";
        return $":root{themePart}{lookPart}";
    }

    // The first block with this selector: the palette's, as the size blocks come after the palettes.
    private static Dictionary<string, string> Block(List<(string Selector, Dictionary<string, string> Variables)> blocks, string selector)
    {
        var found = blocks.FirstOrDefault(block => block.Selector == selector);
        Assert.True(found.Variables is { Count: > 0 }, $"css/app.css has no palette block {selector}");
        return found.Variables;
    }

    // The colours a page with these attributes on <html> gets: the blocks that match, a light one (0,2,0) over a dark
    // one (0,1,0), and a later one over an earlier one of the same kind.
    private static Dictionary<string, string> Palette(List<(string Selector, Dictionary<string, string> Variables)> blocks, string look, string theme, string accent)
    {
        if (accent != Accents[look][0])
        {
            Block(blocks, Selector(look, theme, accent));
        }

        var matching = new List<string> { Selector(null, Dark, null), Selector(look, Dark, null), Selector(look, Dark, accent) };
        if (theme == Light)
        {
            matching.AddRange([Selector(null, Light, null), Selector(look, Light, null), Selector(look, Light, accent)]);
        }

        var palette = new Dictionary<string, string>();
        foreach (var block in blocks.Where(block => matching.Contains(block.Selector)).OrderBy(block => IsLight(block.Selector)))
        {
            foreach (var (name, value) in block.Variables)
            {
                palette[name] = value;
            }
        }

        return palette;
    }

    private async Task<Dictionary<string, string>> PrintPaletteAsync()
    {
        var block = PrintBlock().Match(Comment().Replace(await GetAsync("/app/css/print.css"), ""));
        Assert.True(block.Success, "css/print.css has no print palette block");

        return ColourVariables(block.Groups["body"].Value);
    }

    private static Regex ThemeColorInScript(string look, string theme) =>
        new($@"themeColors = \{{.*?\b{look}: \{{[^}}]*\b{theme}: '(?<colour>#[0-9a-f]{{6}})'", RegexOptions.CultureInvariant);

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

    [GeneratedRegex(@"\.app-title,\s*\.app-title:hover\s*\{(?<body>[^}]*)\}", RegexOptions.CultureInvariant)]
    private static partial Regex AppTitleRule();

    [GeneratedRegex(@"(?m)^(?<selector>:root[^{]*?)\s*\{(?<body>[^}]*)\}")]
    private static partial Regex RootRule();

    [GeneratedRegex(@"^:root(\[data-theme=""light""\])?(:where\(\[data-look=""(calm|ink)""\](\[data-accent=""[a-z]+""\])?\))?$")]
    private static partial Regex AllowedSelector();

    [GeneratedRegex(@"^(radius-|text-|icon-)")]
    private static partial Regex SizeName();

    [GeneratedRegex(@"(?m)^:root,\s*:root\[data-theme\]\s*\{(?<body>[^}]*)\}")]
    private static partial Regex PrintBlock();

    [GeneratedRegex(@"--(?<name>[\w-]+):\s*(?<value>[^;]+);")]
    private static partial Regex Variable();

    [GeneratedRegex(@"(?m)^(:root\[data-(?<name>theme|look)=""(?<value>[a-z]+)""\] )?\.swatch-(?<accent>[a-z]+) \{ --dot: (?<colour>#[0-9a-f]{6}); \}")]
    private static partial Regex SwatchRule();

    // The sauce is the circle with its own fill right after the pan's inside; the spiral is the path with
    // class start-spiral.
    [GeneratedRegex(@"class=""start-pan-inside""/>\s*<circle [^>]*\bfill=""(?<colour>#[0-9a-f]{6})""")]
    private static partial Regex SauceFill();

    [GeneratedRegex(@"class=""start-spiral""[^>]*\sopacity=""(?<opacity>[\d.]+)""")]
    private static partial Regex SpiralOpacity();

    [GeneratedRegex(@"<meta name=""theme-color"" content=""(?<colour>#[0-9a-f]{6})"">")]
    private static partial Regex ThemeColorMeta();
}
