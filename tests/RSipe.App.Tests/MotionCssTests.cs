using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The motion rules in the client's stylesheets (css/motion.css and the loading look; docs/features/motion.md): one set
/// of values in a :root block of its own, and only transform and opacity change, so the browser animates without a layout.
/// </summary>
public sealed partial class MotionCssTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private static readonly string[] Allowed = ["opacity", "transform"];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MotionValues_AreInARootBlockOfTheirOwn_NotInThePalette()
    {
        var css = await CssAsync();

        var blocks = RootBlock().Matches(css).Select(match => match.Groups["body"].Value).ToList();
        var motion = blocks.Where(body => body.Contains("--motion-", StringComparison.Ordinal)).ToList();

        // The first block is the dark palette, which ThemeTests compares with the light one.
        Assert.Single(motion);
        Assert.NotEqual(blocks[0], motion[0]);
        foreach (var name in new[] { "quick", "short", "base", "sweep", "ease", "rise", "slide", "bar-from", "grow-from", "press-to" })
        {
            Assert.Contains($"--motion-{name}:", motion[0], StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task MotionKeyframes_ChangeOnlyOpacityAndTransform()
    {
        var css = await CssAsync();

        var names = Keyframes().Matches(css).Select(match => match.Groups["name"].Value).ToList();
        Assert.NotEmpty(names);
        foreach (Match keyframes in Keyframes().Matches(css))
        {
            var body = BodyAfter(css, keyframes.Index + keyframes.Length);
            var properties = Property().Matches(body).Select(match => match.Groups["name"].Value).Distinct().ToList();
            Assert.True(
                properties.Count > 0 && properties.All(Allowed.Contains),
                $"@keyframes {keyframes.Groups["name"].Value} sets {string.Join(", ", properties)}; only {string.Join(" and ", Allowed)} may change.");
        }
    }

    [Fact]
    public async Task Transitions_ChangeOnlyOpacityAndTransform()
    {
        var css = await CssAsync();

        var transitions = Transition().Matches(css).Select(match => match.Groups["value"].Value).ToList();
        Assert.NotEmpty(transitions);
        foreach (var value in transitions)
        {
            foreach (var part in Regex.Replace(value, @"\([^)]*\)", "").Split(','))
            {
                Assert.True(Allowed.Contains(part.Trim().Split(' ')[0]), $"transition: {value}");
            }
        }
    }

    [Fact]
    public async Task MotionAnimationsAndTransitions_TakeTheirTimeFromTheVariables()
    {
        var css = await CssAsync();

        var declarations = Declaration().Matches(css).Select(match => match.Groups["value"].Value)
            .Where(value => value.Contains("motion-", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(declarations);
        foreach (var value in declarations)
        {
            var withoutVariables = Regex.Replace(value, @"var\([^)]*\)", "");
            Assert.False(LiteralTime().IsMatch(withoutVariables), $"A time is written out in: {value}");
        }
    }

    // The page-change animation skips the loading shapes and the recipe page's head and facts after the known parts (docs/features/loading.md).
    [Fact]
    public async Task PageEnter_SkipsTheLoadingShapesAndTheNoEnterElements()
    {
        var css = await CssAsync();

        Assert.Matches(@"\.app-main\.page-motion\s*>\s*:not\([^)]*\.loading[^)]*\.no-enter[^)]*\)\s*\{\s*animation:\s*var\(--page-enter\)", css);
        // The recipe page's wrapper does not move as one block: its children do, so its loading shapes and facts stay still.
        Assert.Matches(@"\.app-main\.page-motion\s*>\s*\.recipe-body\s*>\s*:not\(\.loading, \.no-enter\),", css);
        Assert.Matches(@"\.app-main\.page-motion\s*>\s*:not\([^)]*\.recipe-body[^)]*\)\s*\{", css);
    }

    // A new page comes from the right, the page before from the left, and a place of the bottom bar only fades
    // (docs/features/motion.md). js/app.js sets data-way; tests/js/app-navigation.test.mjs.
    [Fact]
    public async Task PageEnter_TakesItsSideFromTheWay()
    {
        var css = await CssAsync();

        Assert.Matches(@"(?m)^\.app-main\s*\{\s*--page-enter:\s*motion-slide-from-end;", css);
        Assert.Matches(@"html\[data-way=""back""\] \.app-main\s*\{\s*--page-enter:\s*motion-slide-from-start;", css);
        Assert.Matches(@"html\[data-way=""switch""\] \.app-main\s*\{\s*--page-enter:\s*motion-fade-in;", css);
    }

    // The light band over the loading shapes does not move under "reduce motion" (docs/features/loading.md).
    [Fact]
    public async Task LoadingSweep_IsOffUnderReducedMotion()
    {
        var css = await CssAsync();

        Assert.Matches(@"@media \(prefers-reduced-motion: reduce\)\s*\{\s*\.loading-shape::after\s*\{\s*display:\s*none;", css);
        Assert.Matches(@"\.loading-shape::after\s*\{[^}]*animation:\s*loading-sweep var\(--motion-sweep\)", css);
    }

    // Every screen stylesheet that index.html links, in the order it links them (not print.css, which has a media attribute).
    private async Task<string> CssAsync()
    {
        var client = factory.CreateClient();
        var html = await client.GetStringAsync(new Uri("/app/index.html", UriKind.Relative), Token);
        var files = Stylesheet().Matches(html).Select(match => match.Groups["path"].Value).ToList();
        Assert.NotEmpty(files);

        var css = new System.Text.StringBuilder();
        foreach (var file in files)
        {
            css.Append(await client.GetStringAsync(new Uri($"/app/{file}", UriKind.Relative), Token)).Append('\n');
        }

        return Comment().Replace(css.ToString(), "");
    }

    // The text up to the brace that closes the block whose opening brace is just before <paramref name="start"/>.
    private static string BodyAfter(string css, int start)
    {
        var depth = 1;
        var index = start;
        while (index < css.Length && depth > 0)
        {
            depth += css[index] switch { '{' => 1, '}' => -1, _ => 0 };
            index++;
        }

        return css[start..(index - 1)];
    }

    [GeneratedRegex("""<link rel="stylesheet" href="(?<path>css/[^"]+\.css)">""")]
    private static partial Regex Stylesheet();

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"(?m)^:root\s*\{(?<body>[^}]*)\}")]
    private static partial Regex RootBlock();

    [GeneratedRegex(@"@keyframes\s+(?<name>motion-[\w-]+)\s*\{")]
    private static partial Regex Keyframes();

    [GeneratedRegex(@"(?<![\w-])(?<name>[a-z-]+)\s*:\s*[^;{}]+;")]
    private static partial Regex Property();

    [GeneratedRegex(@"(?<![\w-])transition\s*:\s*(?<value>[^;]+);")]
    private static partial Regex Transition();

    [GeneratedRegex(@"(?<![\w-])(?:animation|transition)\s*:\s*(?<value>[^;]+);")]
    private static partial Regex Declaration();

    [GeneratedRegex(@"(?<![\w.-])\d*\.?\d+m?s\b")]
    private static partial Regex LiteralTime();
}
