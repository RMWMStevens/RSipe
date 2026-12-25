using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The (i) with its detail (Components/InfoText.razor, docs/features/info-button.md): one component that keeps its own
/// open state, a real 44 px button with its aria attributes, and an alert that reads only its short text. The client has
/// no component tests, so the markup is read as text.
/// </summary>
public sealed class InfoTextMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Markup(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path]));

    [Fact]
    public void TheComponent_StartsClosed_AndKeepsItsOwnState()
    {
        var component = Markup("Components", "InfoText.razor");

        Assert.Contains("private bool _open;", component, StringComparison.Ordinal);
        Assert.Contains("hidden=\"@(!_open)\"", component, StringComparison.Ordinal);
        Assert.Contains("<InfoButton", component, StringComparison.Ordinal);
        // The (i) follows the short text and is never inside a label.
        Assert.True(component.IndexOf("@ChildContent", StringComparison.Ordinal) < component.IndexOf("<InfoButton", StringComparison.Ordinal));
        var markup = string.Join('\n', component.Split('\n').Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));
        Assert.DoesNotContain("<label", markup, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryUsage_HasAnIdALabelAndADetail_AndNoTwoOnAFileShareAnId()
    {
        var usages = Directory.EnumerateFiles(Client, "*.razor", SearchOption.AllDirectories)
            .SelectMany(file => File.ReadAllLines(file)
                .Where(line => line.Contains("<InfoText", StringComparison.Ordinal))
                .Select(line => (File: Path.GetFileName(file), Line: line)))
            .ToList();

        Assert.NotEmpty(usages);
        foreach (var (file, line) in usages)
        {
            Assert.Contains("Id=", line, StringComparison.Ordinal);
            Assert.Contains("InfoLabel=", line, StringComparison.Ordinal);
            Assert.Contains("More=", line, StringComparison.Ordinal);
        }

        foreach (var group in usages.GroupBy(usage => usage.File))
        {
            var ids = group.Select(usage => Regex.Match(usage.Line, "Id=\"(@\\([^)]*\\)|[^\"]*)\"").Groups[1].Value).ToList();
            Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
        }
    }

    [Fact]
    public void TheButton_IsARealButtonOf44Px_WithItsAriaAttributes()
    {
        var button = Markup("Components", "InfoButton.razor");
        Assert.Contains("type=\"button\"", button, StringComparison.Ordinal);
        Assert.Contains("aria-expanded=", button, StringComparison.Ordinal);
        Assert.Contains("aria-controls=", button, StringComparison.Ordinal);
        Assert.Contains("aria-label=", button, StringComparison.Ordinal);

        var css = Markup("wwwroot", "css", "editor-fields-and-notices.css");
        var rule = css.IndexOf(".info-button {", StringComparison.Ordinal);
        Assert.InRange(rule, 0, css.IndexOf(".info-button[aria-expanded", StringComparison.Ordinal));
        var block = css[rule..css.IndexOf('}', rule)];
        Assert.Contains("width: 44px;", block, StringComparison.Ordinal);
        Assert.Contains("height: 44px;", block, StringComparison.Ordinal);
    }

    // An alert reads out only its short text: no div that wraps an (i) carries the alert role (it would read the button
    // and the detail too), and an alert inside an (i) sits on the short text's own paragraph.
    [Theory]
    [InlineData("Components", "ReminderSettings.razor")]
    [InlineData("Components", "InviteSettings.razor")]
    [InlineData("Scanning", "BarcodeScanner.razor")]
    [InlineData("Pages", "SwapsPage.razor")]
    public void AnAlert_WithAnInfoButton_ReadsOnlyItsShortText(string folder, string file)
    {
        var lines = File.ReadAllLines(Path.Combine(Client, folder, file));
        var inside = false;
        var alerts = 0;

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.Contains("<InfoText", StringComparison.Ordinal))
            {
                inside = true;
                AssertNoAlertOnAncestorDiv(lines, i, file);
            }

            if (inside && line.Contains("role=", StringComparison.Ordinal) && line.Contains("alert", StringComparison.Ordinal))
            {
                alerts++;
                Assert.Contains("<p", line, StringComparison.Ordinal);
            }

            if (line.Contains("</InfoText>", StringComparison.Ordinal))
            {
                inside = false;
            }
        }

        Assert.True(alerts > 0, $"{file} holds no alert next to an (i).");
    }

    private static void AssertNoAlertOnAncestorDiv(string[] lines, int infoTextLine, string file)
    {
        var depth = 0;
        for (var j = infoTextLine - 1; j >= 0; j--)
        {
            var line = lines[j];
            var opens = Regex.Matches(line, "<div").Count;
            var closes = Regex.Matches(line, "</div>").Count;
            if (opens > 0 && closes > 0)
                continue; // A div that opens and closes on one line wraps nothing below.
            if (closes > 0)
            {
                depth += closes;
                continue;
            }
            if (opens == 0)
                continue;
            if (depth > 0)
            {
                depth -= opens;
                continue;
            }
            Assert.False(line.Contains("role=", StringComparison.Ordinal) && line.Contains("alert", StringComparison.Ordinal),
                $"{file}: the div on line {j + 1} wraps an (i) and carries the alert role.");
        }
    }
}
