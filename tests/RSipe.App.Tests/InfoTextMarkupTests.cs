using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The (i) with its detail (Components/InfoText.razor, Components/WarningNotice.razor, docs/features/info-button.md):
/// one component that keeps its own open state, a real 44 px button with its aria attributes, a name per detail, no
/// (i) inside a label, and a live region that reads only the short text. The client has no component tests, so the
/// markup is read as text, over every .razor file of the client.
/// </summary>
public sealed class InfoTextMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Markup(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path]));

    // One usage per line: the component tag with its id, InfoLabel and More attributes on that line. WarningNotice
    // names its id parameter MessageId (it pairs with Message); InfoText's Id is the detail panel's id.
    private static List<(string File, string Line, string IdName)> Usages() => Directory.EnumerateFiles(Client, "*.razor", SearchOption.AllDirectories)
        .SelectMany(file => File.ReadAllLines(file)
            .Where(line => line.Contains("<InfoText", StringComparison.Ordinal) || line.Contains("<WarningNotice", StringComparison.Ordinal))
            .Select(line => (File: Path.GetFileName(file), Line: line, IdName: line.Contains("<WarningNotice", StringComparison.Ordinal) ? "MessageId" : "Id")))
        .ToList();

    // An attribute's value runs to the quote that ends the attribute: the one before the next attribute's name, the
    // tag's end (/>, >) or the line's end. A quote inside the value (such as @Food["Key"] or a ternary's two labels)
    // is part of the value, so the name-per-detail check compares whole names and a failure quotes one whole.
    private static string Attribute(string line, string name)
    {
        var match = Regex.Match(line, $"{name}=\"(.*?)\"(?=\\s+[\\w@-]+\\s*=|\\s*/?>|$)");
        return match.Groups[1].Value;
    }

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
    public void EveryUsage_HasAnIdALabelAndADetail_AndNoTwoOnAFileShareAnIdOrName()
    {
        var usages = Usages();

        Assert.NotEmpty(usages);
        foreach (var (file, line, idName) in usages)
        {
            Assert.True(Attribute(line, idName).Length > 0, $"{file}: {line.Trim()}");
            Assert.True(Attribute(line, "InfoLabel").Length > 0, $"{file}: {line.Trim()}");
            Assert.True(Attribute(line, "More").Length > 0, $"{file}: {line.Trim()}");
        }

        foreach (var group in usages.GroupBy(usage => usage.File))
        {
            var ids = group.Select(usage => Attribute(usage.Line, usage.IdName)).ToList();
            Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());

            // No two (i)s on a page share a name unless they open the same detail: SwapsPage's error notices never
            // show together (one message at a time) and open the same detail, so they may share its name. Two
            // different details may not share a name.
            foreach (var named in group.GroupBy(usage => Attribute(usage.Line, "InfoLabel")))
            {
                var details = named.Select(usage => Attribute(usage.Line, "More")).Distinct(StringComparer.Ordinal).ToList();
                Assert.True(details.Count == 1, $"{group.Key}: the name {named.Key} opens {details.Count} different details.");
            }
        }
    }

    // The (i) is never inside an open <label>: tapping it would flip the control. Checked on the places that use
    // it, not only on InfoText itself.
    [Fact]
    public void NoUsage_SitsInsideAnOpenLabel()
    {
        foreach (var file in Directory.EnumerateFiles(Client, "*.razor", SearchOption.AllDirectories))
        {
            var depth = 0;
            foreach (var line in File.ReadAllLines(file))
            {
                var tag = line.Contains("<InfoText", StringComparison.Ordinal) ? line.IndexOf("<InfoText", StringComparison.Ordinal)
                    : line.IndexOf("<WarningNotice", StringComparison.Ordinal);
                if (tag >= 0)
                {
                    var before = line[..tag];
                    var openedHere = Regex.Matches(before, "<label").Count - Regex.Matches(before, "</label>").Count;
                    Assert.True(depth + openedHere <= 0, $"{Path.GetFileName(file)}: an (i) inside an open <label>: {line.Trim()}");
                }

                depth = Math.Max(0, depth + Regex.Matches(line, "<label").Count - Regex.Matches(line, "</label>").Count);
            }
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

    // A live region reads out only the short text: WarningNotice puts the role on the short text's own paragraph,
    // and the (i) and the detail come after it, outside the role.
    [Fact]
    public void WarningNotice_PutsTheLiveRoleOnTheShortTextsOwnParagraph()
    {
        var component = Markup("Components", "WarningNotice.razor");
        var lines = component.Split('\n');

        var paragraph = lines.First(line => line.Contains("role=\"@Role\"", StringComparison.Ordinal));
        Assert.Contains("<p", paragraph, StringComparison.Ordinal);

        var box = lines.First(line => line.Contains("notice notice-warning", StringComparison.Ordinal));
        Assert.DoesNotContain("role=", box, StringComparison.Ordinal);

        var roleAt = component.IndexOf("role=\"@Role\"", StringComparison.Ordinal);
        var buttonAt = component.IndexOf("<InfoButton", StringComparison.Ordinal);
        var panelAt = component.IndexOf("class=\"info-panel\"", StringComparison.Ordinal);
        Assert.True(roleAt < buttonAt && buttonAt < panelAt, "The (i) and the detail must sit outside the live role.");
    }

    // No box around an (i) carries a live role (alert or status): it would read the button's name with the message,
    // and the detail again when it opens. Read on the files that show a notice with an (i): the WarningNotice call
    // sites and the contributed variation's notice. (Layout/InstallBanner.razor keeps its always-present status
    // region around the whole banner, buttons included, as on main: that region announces the banner and takes the
    // focus, a different pattern.)
    [Theory]
    [InlineData("Components", "ReminderSettings.razor")]
    [InlineData("Components", "InviteSettings.razor")]
    [InlineData("Scanning", "BarcodeScanner.razor")]
    [InlineData("Pages", "SwapsPage.razor")]
    [InlineData("Pages", "ContributedVariationPage.razor")]
    public void NoBoxAroundAnInfoButton_CarriesALiveRole(string folder, string file)
    {
        var lines = File.ReadAllLines(Path.Combine(Client, folder, file));
        var usages = 0;
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].Contains("<InfoText", StringComparison.Ordinal) || lines[i].Contains("<WarningNotice", StringComparison.Ordinal))
            {
                usages++;
                AssertNoLiveRoleOnAncestorDiv(lines, i, file);
            }
        }

        // A file that lost its (i) entirely would pass silently: each theory file must still show one.
        Assert.True(usages > 0, $"{file}: no <InfoText or <WarningNotice line left, so this theory checks nothing.");
    }

    private static void AssertNoLiveRoleOnAncestorDiv(string[] lines, int infoTextLine, string file)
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
            Assert.False(line.Contains("role=", StringComparison.Ordinal) && (line.Contains("alert", StringComparison.Ordinal) || line.Contains("status", StringComparison.Ordinal)),
                $"{file}: the div on line {j + 1} wraps an (i) and carries a live role.");
        }
    }
}
