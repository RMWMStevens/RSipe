using System.Globalization;
using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The app has one set of text sizes, corner sizes and gap steps (css/app.css). This reads the stylesheets the app page
/// links, as served, so every new rule uses them too. css/print.css is for paper and is left out.
/// </summary>
public sealed partial class SizeCssTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private const string PrintSheet = "css/print.css";

    [Fact]
    public async Task EveryFontSize_IsOneOfTheTextSizes()
    {
        var loose = await LooseValuesAsync(FontSize(), value => TextSize().IsMatch(value));

        Assert.Empty(loose);
    }

    [Fact]
    public async Task EveryBorderRadius_IsOneOfTheCornerSizes()
    {
        var loose = await LooseValuesAsync(BorderRadius(), value => Parts(value).All(part => Radius().IsMatch(part)));

        Assert.Empty(loose);
    }

    [Fact]
    public async Task EveryGap_IsAStepOfAQuarterRem()
    {
        var loose = await LooseValuesAsync(Gap(), value => Parts(value).All(IsGapStep));

        Assert.Empty(loose);
    }

    // Each "file: value" of the property that the check refuses.
    private async Task<List<string>> LooseValuesAsync(Regex property, Func<string, bool> allowed)
    {
        using var client = factory.CreateClient();
        var page = await client.GetStringAsync(new Uri("/app/index.html", UriKind.Relative));
        var sheets = Stylesheet().Matches(page).Select(match => match.Groups["path"].Value).Where(path => path != PrintSheet).ToList();
        Assert.NotEmpty(sheets);

        var loose = new List<string>();
        foreach (var sheet in sheets)
        {
            var css = Comment().Replace(await client.GetStringAsync(new Uri($"/app/{sheet}", UriKind.Relative)), "");
            foreach (Match match in property.Matches(css))
            {
                var value = match.Groups["value"].Value.Trim();
                if (!allowed(value))
                {
                    loose.Add($"{sheet}: {value}");
                }
            }
        }

        return loose;
    }

    private static string[] Parts(string value) => value.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    // 0, .125rem, or a multiple of .25rem.
    private static bool IsGapStep(string part)
    {
        if (part == "0")
        {
            return true;
        }

        if (!part.EndsWith("rem", StringComparison.Ordinal) ||
            !decimal.TryParse(part[..^3], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var rem))
        {
            return false;
        }

        return rem == 0.125m || rem % 0.25m == 0;
    }

    [GeneratedRegex("""<link rel="stylesheet" href="(?<path>css/[^"]+\.css)">""")]
    private static partial Regex Stylesheet();

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"(?<![\w-])font-size\s*:(?<value>[^;{}]+)")]
    private static partial Regex FontSize();

    [GeneratedRegex(@"(?<![\w-])border(?:-[a-z]+)*-radius\s*:(?<value>[^;{}]+)")]
    private static partial Regex BorderRadius();

    [GeneratedRegex(@"(?<![\w-])(?:row-|column-)?gap\s*:(?<value>[^;{}]+)")]
    private static partial Regex Gap();

    // The two percentages are the text size setting on html (css/app.css): every size in rem follows it.
    [GeneratedRegex(@"^(var\(--text-(xs|s|m|l|xl|2xl)\)|1rem|inherit|112\.5%|125%)$")]
    private static partial Regex TextSize();

    [GeneratedRegex(@"^(var\(--radius-(s|m|l|pill)\)|0|50%|22%|inherit)$")]
    private static partial Regex Radius();
}
