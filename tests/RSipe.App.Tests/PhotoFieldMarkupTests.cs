using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the photo field's markup and style (docs/features/photos.md). The client has no component tests, so the markup is read
/// as text. How it behaves in a browser is checked on a running app.
/// </summary>
public sealed class PhotoFieldMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Text(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path]));

    private static int Count(string text, string value) => text.Split(value, StringSplitOptions.None).Length - 1;

    [Fact]
    public void PhotoField_ShowsTheSameTileWhileEmpty_AndKeepsThePreviewWithChangeAndRemove()
    {
        var field = Text("Components", "PhotoField.razor");

        Assert.Contains("<PhotoTile Title=\"@Text[\"AddPhoto\"]\">", field, StringComparison.Ordinal);
        var tile = field.IndexOf("<PhotoTile", StringComparison.Ordinal);
        var input = field.IndexOf("type=\"file\"", tile, StringComparison.Ordinal);
        var line = field[input..field.IndexOf('\n', input)];
        Assert.Contains("accept=\"image/*\"", line, StringComparison.Ordinal);
        Assert.DoesNotContain("multiple", line, StringComparison.Ordinal);
        Assert.Contains("class=\"photo-preview\"", field, StringComparison.Ordinal);
        Assert.Contains("@Text[\"ChangePhoto\"]", field, StringComparison.Ordinal);
        Assert.Contains("@Text[\"RemovePhoto\"]", field, StringComparison.Ordinal);
        // Without height: auto the img's height attribute beats the aspect ratio.
        Assert.Matches(@"\.photo-preview \{[^}]*\bheight: auto;[^}]*\baspect-ratio: 16 / 9;", Text("wwwroot", "css", "share-dialog-and-recipe-list.css"));
    }

    [Fact]
    public void PhotoFieldInputs_MarkTheirErrorAndStayFocusableWhileOff()
    {
        var field = Text("Components", "PhotoField.razor");

        Assert.Equal(2, Count(field, "disabled=\"@(!_ready)\" aria-disabled=\"@(Disabled ? \"true\" : null)\""));
        Assert.Equal(2, Count(field, "aria-invalid=\"@(_error is null ? null : \"true\")\""));
        var css = Text("wwwroot", "css", "share-dialog-and-recipe-list.css");
        foreach (var look in new[] { "photo-pick", "photo-tile" })
        {
            Assert.Matches($@"\.{look}:has\(input:disabled\),\s*\.{look}:has\(input\[aria-disabled=""true""\]\) \{{", css);
        }
    }

    [Fact]
    public void PhotoField_AfterTheFirstPickAndARemove_FocusesTheInputThatReplacesTheOldControl()
    {
        // The tile and the preview replace each other, so the control that had the focus leaves the page.
        var field = Text("Components", "PhotoField.razor");

        Assert.Contains("_focusInput = !hadPreview;", field, StringComparison.Ordinal);
        var remove = field.IndexOf("private async Task RemoveClicked", StringComparison.Ordinal);
        Assert.Contains("_focusInput = true;", field[remove..], StringComparison.Ordinal);
        // Only when nothing has the focus: a pick takes a moment, and the user may be typing elsewhere by then.
        Assert.Contains("\"rsipe.focusIfLost\", $\"#{InputId}\"", field, StringComparison.Ordinal);
    }
}
