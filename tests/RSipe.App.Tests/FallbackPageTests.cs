using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The page Apache shows when the app is down (deploy/rsipe-fallback.html). Apache serves it on its
/// own, so it holds a copy of the app's Calm colours, and its policy names its style by hash.
/// </summary>
public sealed partial class FallbackPageTests
{
    private static readonly string Page = ReadSource("deploy/rsipe-fallback.html");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_colours_are_those_of_the_look_calm(bool dark)
    {
        // Calm dark is app.css's first :root block, Calm light its :root[data-theme="light"] block.
        var app = Variables(ReadSource("src/RSipe.Client/wwwroot/css/app.css"), dark ? RootBlock() : AppLight());
        var page = Variables(Page, dark ? PageDark() : RootBlock());

        Assert.All(page, variable => Assert.Equal(app[variable.Key], variable.Value));
        Assert.Equal(["bg", "fill", "focus", "lift", "muted", "on-accent", "panel", "text"], page.Keys.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(false, "text", "panel", 4.5)]
    [InlineData(false, "muted", "panel", 4.5)]
    [InlineData(false, "on-accent", "fill", 4.5)]
    [InlineData(false, "fill", "panel", 3)]
    [InlineData(false, "focus", "panel", 3)]
    [InlineData(true, "text", "panel", 4.5)]
    [InlineData(true, "muted", "panel", 4.5)]
    [InlineData(true, "on-accent", "fill", 4.5)]
    [InlineData(true, "fill", "panel", 3)]
    [InlineData(true, "focus", "panel", 3)]
    public void The_colours_have_enough_contrast(bool dark, string front, string back, double least)
    {
        var page = Variables(Page, dark ? PageDark() : RootBlock());

        var ratio = ThemeTests.Contrast(ThemeTests.Rgb(page[front]), ThemeTests.Rgb(page[back]));

        Assert.True(ratio >= least, $"--{front} on --{back} is {ratio:F2}:1, under {least}:1");
    }

    [Fact]
    public void The_page_says_both_sentences_and_asks_the_same_address_again()
    {
        Assert.Contains(">RSipe is zo terug, probeer het zo nog eens.</p>", Page, StringComparison.Ordinal);
        Assert.Contains("lang=\"en\">RSipe is back in a moment, check back soon.</p>", Page, StringComparison.Ordinal);
        // An empty href is the address in the address bar, so no script is needed.
        Assert.Contains("href=\"\"><span>Opnieuw proberen / <span lang=\"en\">Try again</span>", Page, StringComparison.Ordinal);
    }

    [Fact]
    public void The_page_loads_nothing()
    {
        // The app is down, and the policy lets nothing through but the one style block.
        Assert.DoesNotMatch(Outside(), Page);
        Assert.Single(StyleBlock().Matches(Page));
    }

    [Theory]
    [InlineData("deploy/rsipe-com-ssl.conf")]
    [InlineData("deploy/tests/test-apache.sh")]
    public void The_policy_allows_the_style_of_the_page(string file)
    {
        var style = StyleBlock().Match(Page).Groups["body"].Value;
        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(style)));
        var policy = $"default-src 'none'; style-src 'sha256-{hash}'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";

        Assert.True(ReadSource(file).Contains(policy, StringComparison.Ordinal),
            $"{file} does not allow the style of rsipe-fallback.html. Its policy must be: {policy}");
    }

    // With LF line ends, as git stores the files and a browser hashes the style.
    private static string ReadSource(string path) =>
        File.ReadAllText(Path.Combine(Repository.Root(), path)).ReplaceLineEndings("\n");

    private static Dictionary<string, string> Variables(string css, Regex blockPattern)
    {
        var block = blockPattern.Match(Comment().Replace(css, ""));
        Assert.True(block.Success, "The stylesheet has no such palette block");
        return Variable().Matches(block.Groups["body"].Value)
            .ToDictionary(match => match.Groups["name"].Value, match => match.Groups["value"].Value.Trim());
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"--(?<name>[\w-]+):\s*(?<value>[^;]+);")]
    private static partial Regex Variable();

    // The first :root block: indented in the page's <style>, at the start of a line in app.css.
    [GeneratedRegex(@"(?m)^\s*:root\s*\{(?<body>[^}]*)\}")]
    private static partial Regex RootBlock();

    [GeneratedRegex(@"prefers-color-scheme: dark\)\s*\{\s*:root\s*\{(?<body>[^}]*)\}")]
    private static partial Regex PageDark();

    [GeneratedRegex(@"(?m)^:root\[data-theme=""light""\]\s*\{(?<body>[^}]*)\}")]
    private static partial Regex AppLight();

    [GeneratedRegex(@"<style>(?<body>.*?)</style>", RegexOptions.Singleline)]
    private static partial Regex StyleBlock();

    // A script, a linked or embedded file, a url in the style, or a style attribute, which the hash does not cover.
    [GeneratedRegex(@"<script|<link|<img|<iframe|\ssrc=|url\(|@import|\sstyle=", RegexOptions.IgnoreCase)]
    private static partial Regex Outside();
}
