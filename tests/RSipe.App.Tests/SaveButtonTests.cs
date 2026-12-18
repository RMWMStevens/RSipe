using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the Save button's result (docs/features/save-button.md). The client has no component tests, so the markup is read as text.
/// How it behaves in a browser is checked on a running app.
/// </summary>
public sealed partial class SaveButtonTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    // The four Save buttons that showed a "saved" line use the component, and no plain Save button is left on those pages.
    [Theory]
    [InlineData("Pages/GroupPage.razor", 2)]
    [InlineData("Pages/FoodRulesPage.razor", 1)]
    [InlineData("Scanning/ProductPage.razor", 1)]
    public void SavePage_UsesTheSaveButton_AndKeepsNoSavedLine(string page, int buttons)
    {
        var markup = File.ReadAllText(Path.Combine(Client, page));

        Assert.Equal(buttons, SaveButtonTag().Count(markup));
        Assert.DoesNotMatch(PlainSaveButton(), markup);
        // The saved sentence is for screen readers only: it never sits in a visible note.
        Assert.DoesNotMatch(SavedNote(), markup);
        Assert.Contains("visually-hidden", markup, StringComparison.Ordinal);
    }

    // A check mark that is hidden from a screen reader, the word "Saved", 2 seconds, and the class that makes it green.
    [Fact]
    public void SaveButton_ShowsACheckMarkAndTheWord_ForTwoSeconds()
    {
        var markup = File.ReadAllText(Path.Combine(Client, "Components", "SaveButton.razor"));

        Assert.Contains("TimeSpan.FromSeconds(2)", markup, StringComparison.Ordinal);
        Assert.Contains("button-saved", markup, StringComparison.Ordinal);
        Assert.Contains("aria-hidden=\"true\"", markup, StringComparison.Ordinal);
        Assert.Contains("Text[\"Saved\"]", markup, StringComparison.Ordinal);
        Assert.Contains("StopTimer();", markup, StringComparison.Ordinal);
        // A button that appears with Saved already true shows nothing.
        Assert.Contains("OnInitialized() => _wasSaved = Saved", markup, StringComparison.Ordinal);
    }

    // The change is instant: the green look has no transition.
    [Fact]
    public void SavedLook_HasNoTransition()
    {
        var css = File.ReadAllText(Path.Combine(Client, "wwwroot", "css", "page-top-and-buttons.css"));
        var rule = SavedRule().Match(css);

        Assert.True(rule.Success, "css/page-top-and-buttons.css has no .button-saved rule");
        Assert.DoesNotContain("transition", rule.Value, StringComparison.Ordinal);
    }

    [GeneratedRegex("<SaveButton ")]
    private static partial Regex SaveButtonTag();

    [GeneratedRegex(@"<button[^>]*>@Text\[""(Save|TimeSave)""\]")]
    private static partial Regex PlainSaveButton();

    [GeneratedRegex(@"class=""note""[^>]*>@\(?_?\w*[sS]aved")]
    private static partial Regex SavedNote();

    [GeneratedRegex(@"\.button-saved,\s*\.button-saved:hover\s*\{[^}]*\}")]
    private static partial Regex SavedRule();
}
