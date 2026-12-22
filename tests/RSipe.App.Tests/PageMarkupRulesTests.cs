using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Rules that every page must keep, read from the source: the project has no component test host.
/// </summary>
public sealed partial class PageMarkupRulesTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    // The start counts on whichever page the app starts: a page that records nothing leaves it to the next one, far too late.
    [Fact]
    public void EveryPage_RecordsTheStartTime()
    {
        var files = Directory.GetFiles(Client, "*.cs", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(Client, "*.razor", SearchOption.AllDirectories))
            .Where(file => !IsBuildOutput(file))
            .ToArray();

        // The source of a component: its markup, its partial files and the class it inherits.
        string SourceOf(string name)
        {
            var source = string.Concat(files
                .Where(file => Path.GetFileName(file).StartsWith(name + ".", StringComparison.Ordinal))
                .Select(File.ReadAllText));
            var parent = Inherits().Match(source);
            return parent.Success ? source + SourceOf(parent.Groups[1].Value) : source;
        }

        var pages = files.Where(file => file.EndsWith(".razor", StringComparison.Ordinal) && PageLine().IsMatch(File.ReadAllText(file))).ToArray();

        Assert.NotEmpty(pages);
        Assert.DoesNotContain(
            pages.Select(Path.GetFileNameWithoutExtension),
            name => !SourceOf(name!).Contains("RecordOnce()", StringComparison.Ordinal));
    }

    // Typed text lives in memory only: the class blocks the pull-to-refresh and the automatic app update.
    [Theory]
    [InlineData("ScanPage.razor")]
    [InlineData("ProductPage.razor")]
    public void ScanningPage_BlocksAReload(string page) =>
        Assert.Contains("<div class=\"page-top no-pull-refresh\">", File.ReadAllText(Path.Combine(Client, "Scanning", page)), StringComparison.Ordinal);

    private static bool IsBuildOutput(string file)
    {
        var folders = Path.GetRelativePath(Client, file).Split(Path.DirectorySeparatorChar);
        return folders[0] is "bin" or "obj";
    }

    [GeneratedRegex("^@page ", RegexOptions.Multiline)]
    private static partial Regex PageLine();

    [GeneratedRegex(@"^@inherits (\w+)", RegexOptions.Multiline)]
    private static partial Regex Inherits();
}
