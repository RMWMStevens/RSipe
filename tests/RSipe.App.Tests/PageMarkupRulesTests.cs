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

    // Blazor drops the white space before an @if, so a bracket note there runs into the word before it without @(" ").
    [Fact]
    public void BracketNote_HasASpaceBeforeIt()
    {
        var notes = Directory.GetFiles(Client, "*.razor", SearchOption.AllDirectories)
            .SelectMany(file => File.ReadLines(file).Select(line => (Name: Path.GetFileName(file), Line: line.Trim())))
            .Where(found => found.Line.Contains("<span class=\"note\">(", StringComparison.Ordinal))
            .ToArray();

        Assert.NotEmpty(notes);
        Assert.DoesNotContain(notes, found => !found.Line.Contains("@(\" \")<span class=\"note\">(", StringComparison.Ordinal));
    }

    // Typed text lives in memory only: the class blocks the pull-to-refresh and the automatic app update.
    [Theory]
    [InlineData("ScanPage.razor")]
    [InlineData("ProductPage.razor")]
    public void ScanningPage_BlocksAReload(string page) =>
        Assert.Contains("<div class=\"page-top no-pull-refresh\">", File.ReadAllText(Path.Combine(Client, "Scanning", page)), StringComparison.Ordinal);

    // Food rules can hold health data, so the "Leave out" line of cooking mode stays off paper (docs/features/printing.md).
    [Fact]
    public void CookingLeaveOutLine_IsNotPrinted() =>
        Assert.Contains(
            "class=\"food-cook-leave-out no-print\"",
            File.ReadAllText(Path.Combine(Client, "Components", "CookingStepBody.razor")),
            StringComparison.Ordinal);

    // The session ends before the page leaves, so Home shows the sign-in form and not the member's data.
    [Fact]
    public void ImportJobPage_OnSignedOut_EndsTheSessionBeforeItLeaves()
    {
        var page = File.ReadAllText(Path.Combine(Client, "Pages", "ImportJobPage.razor"));
        var ended = page.IndexOf("await Account.SessionEndedAsync();", StringComparison.Ordinal);
        var left = page.IndexOf("Navigation.BackOrTo(\"\")", StringComparison.Ordinal);

        Assert.True(ended >= 0 && left > ended);
    }

    [GeneratedRegex("^@page ", RegexOptions.Multiline)]
    private static partial Regex PageLine();

    [GeneratedRegex(@"^@inherits (\w+)", RegexOptions.Multiline)]
    private static partial Regex Inherits();
}
