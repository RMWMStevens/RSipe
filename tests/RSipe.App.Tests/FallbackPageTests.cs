using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The page Apache shows when the app is down (deploy/rsipe-fallback.html). Apache serves it on its
/// own, so it holds a copy of the app's Calm colours, the name's own --brand, and the logo, and its
/// policy names its style by hash.
/// </summary>
public sealed partial class FallbackPageTests
{
    private static readonly string Page = ReadSource("deploy/rsipe-fallback.html");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Palette_InBothThemes_RepeatsTheAppsCalmValues(bool dark)
    {
        // Calm dark is app.css's first :root block, Calm light its :root[data-theme="light"] block.
        var app = CssPalette.Variables(ReadSource("src/RSipe.Client/wwwroot/css/app.css"), dark ? CssPalette.Root() : CssPalette.AppLight());
        var page = PagePalette(dark);

        // --brand colours the name next to the logo. app.css sets no --brand, so its value is checked here, not against the app.
        Assert.Equal(dark ? "#5b9dff" : "#1b5cc8", page["brand"]);
        Assert.All(page.Where(pair => pair.Key != "brand"), pair => Assert.Equal(app[pair.Key], pair.Value));
        Assert.Equal(["accent", "bg", "brand", "fill", "focus", "lift", "muted", "on-accent", "panel", "text"], page.Keys.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(false, "text", "panel", 4.5)]
    [InlineData(false, "muted", "panel", 4.5)]
    [InlineData(false, "accent", "panel", 4.5)]
    [InlineData(false, "brand", "panel", 4.5)]
    [InlineData(false, "on-accent", "fill", 4.5)]
    [InlineData(false, "fill", "panel", 3)]
    [InlineData(false, "focus", "panel", 3)]
    [InlineData(true, "text", "panel", 4.5)]
    [InlineData(true, "muted", "panel", 4.5)]
    [InlineData(true, "accent", "panel", 4.5)]
    [InlineData(true, "brand", "panel", 4.5)]
    [InlineData(true, "on-accent", "fill", 4.5)]
    [InlineData(true, "fill", "panel", 3)]
    [InlineData(true, "focus", "panel", 3)]
    public void Pair_HasEnoughContrast(bool dark, string front, string back, double least)
    {
        var page = PagePalette(dark);

        var ratio = ThemeTests.Contrast(ThemeTests.Rgb(page[front]), ThemeTests.Rgb(page[back]));

        Assert.True(ratio >= least, $"--{front} on --{back} is {ratio:F2}:1, under {least}:1");
    }

    // The name next to the logo is blue: --brand, whose contrast on the panel the pairs above check.
    [Fact]
    public void Name_NextToTheLogo_UsesTheBrand()
    {
        Assert.Matches(@"h1 \{[^}]*color: var\(--brand\);", Page);
    }

    [Fact]
    public void Page_WhenShown_SaysBothSentencesAndLinksToTheAskedAddress()
    {
        Assert.Contains(">RSipe is zo terug, probeer het zo nog eens.</p>", Page, StringComparison.Ordinal);
        Assert.Contains("lang=\"en\">RSipe is back in a moment, check back soon.</p>", Page, StringComparison.Ordinal);
        // An empty href is the address in the address bar, so no script is needed.
        Assert.Contains("href=\"\">Opnieuw proberen / <span lang=\"en\">Try again</span></a>", Page, StringComparison.Ordinal);
    }

    [Fact]
    public void Page_WhenTheAppIsDown_LoadsNothing()
    {
        // The policy lets nothing through but the one style block.
        Assert.DoesNotMatch(Outside(), Page);
        Assert.Single(StyleBlock().Matches(Page));
    }

    [Fact]
    public void Logo_InThePage_HasTheShapesOfTheAppIcon()
    {
        var shapes = Shape().Matches(ReadSource("tools/render-icons/logo.svg")).Select(match => match.Value).ToList();

        Assert.NotEmpty(shapes);
        Assert.All(shapes, shape => Assert.Contains(shape, Page, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("deploy/rsipe-com-ssl.conf")]
    [InlineData("deploy/tests/test-apache.sh")]
    public void Policy_InTheServerFiles_AllowsThePagesStyle(string file)
    {
        var style = StyleBlock().Match(Page).Groups["body"].Value;
        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(style)));
        var policy = $"default-src 'none'; style-src 'sha256-{hash}'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";

        Assert.True(ReadSource(file).Contains(policy, StringComparison.Ordinal),
            $"{file} does not allow the style of rsipe-fallback.html. Its policy must be: {policy}");
    }

    // The page's first :root block is the light palette, the one under the media query the dark one.
    private static Dictionary<string, string> PagePalette(bool dark) =>
        CssPalette.Variables(Page, dark ? CssPalette.MediaDark() : CssPalette.Root());

    // With LF line ends, as git stores the files and a browser hashes the style.
    private static string ReadSource(string path) =>
        File.ReadAllText(Path.Combine(Repository.Root(), path)).ReplaceLineEndings("\n");

    [GeneratedRegex(@"<style>(?<body>.*?)</style>", RegexOptions.Singleline)]
    private static partial Regex StyleBlock();

    // A script, a linked or embedded file, a url in the style, or a style attribute, which the hash does not cover.
    [GeneratedRegex(@"<script|<link|<img|<iframe|\ssrc=|url\(|@import|\sstyle=", RegexOptions.IgnoreCase)]
    private static partial Regex Outside();

    // What draws the logo's R: its stem (not the background rect), the leg's points, the bowl's path, line width, ends and joins.
    [GeneratedRegex(@"<rect x=[^>]*/>|\s(points|d|stroke-[a-z]+)=""[^""]*""")]
    private static partial Regex Shape();
}
