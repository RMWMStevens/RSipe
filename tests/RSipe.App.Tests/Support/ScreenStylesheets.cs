using System.Text.RegularExpressions;

namespace RSipe.App.Tests.Support;

/// <summary>The stylesheets the app page links for the screen, as served.</summary>
internal static partial class ScreenStylesheets
{
    /// <summary>
    /// Returns the path and the text without comments of each, in the order index.html links them. css/print.css has a
    /// media attribute, so it is not one of them.
    /// </summary>
    public static async Task<List<(string Path, string Css)>> ReadAsync(AppFactory factory, CancellationToken token)
    {
        using var client = factory.CreateClient();
        var html = await client.GetStringAsync(new Uri("/app/index.html", UriKind.Relative), token);
        var paths = Stylesheet().Matches(html).Select(match => match.Groups["path"].Value).ToList();
        Assert.NotEmpty(paths);

        var sheets = new List<(string, string)>();
        foreach (var path in paths)
        {
            var css = await client.GetStringAsync(new Uri($"/app/{path}", UriKind.Relative), token);
            sheets.Add((path, Comment().Replace(css, "")));
        }

        return sheets;
    }

    [GeneratedRegex("""<link rel="stylesheet" href="(?<path>css/[^"]+\.css)">""")]
    private static partial Regex Stylesheet();

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();
}
