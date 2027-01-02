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
    public void PhotoField_AfterAPickAndWhenTheWaitEnds_FocusesTheControlThatReplacesTheOldOne()
    {
        // The tile, the preview and the busy block replace each other, so the control that had the focus leaves the page.
        var field = Text("Components", "PhotoField.razor");

        // The wait starts: the focus goes to the stop button.
        Assert.Contains("_focusStop = true;", field, StringComparison.Ordinal);
        Assert.Contains("\"rsipe.focusIfLost\", $\"#{InputId}-stop\"", field, StringComparison.Ordinal);
        // The wait ends, with an answer, an error or the stop button: back to the file input, as after a remove.
        var picked = field.IndexOf("private async Task PickedAsync", StringComparison.Ordinal);
        var stop = field.IndexOf("private void StopClicked", StringComparison.Ordinal);
        Assert.Contains("_focusInput = true;", field[picked..stop], StringComparison.Ordinal);
        Assert.Contains("_focusInput = true;", field[stop..], StringComparison.Ordinal);
        var remove = field.IndexOf("private async Task RemoveClicked", StringComparison.Ordinal);
        Assert.Contains("_focusInput = true;", field[remove..], StringComparison.Ordinal);
        // Only when nothing has the focus: a pick takes a moment, and the user may be typing elsewhere by then.
        Assert.Contains("\"rsipe.focusIfLost\", $\"#{InputId}\"", field, StringComparison.Ordinal);
    }

    [Fact]
    public void PhotoField_WhileAPickIsMadeReady_ShowsTheGreyBlockWithWordsAndAStopButton()
    {
        var field = Text("Components", "PhotoField.razor");

        // The block takes the photo's place, with the app's sweep, the words and a way out.
        Assert.Contains("@if (Slot.Preparing)", field, StringComparison.Ordinal);
        Assert.Contains("class=\"loading-shape photo-busy\"", field, StringComparison.Ordinal);
        Assert.Contains("@Text[\"PhotoPreparing\"]", field, StringComparison.Ordinal);
        Assert.Contains("id=\"@(InputId)-stop\"", field, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"@Text[\"PhotoStop\"]\"", field, StringComparison.Ordinal);
        Assert.Contains("@onclick=\"StopClicked\"", field, StringComparison.Ordinal);
        // The words reach a screen reader from a status region that is in the page before the pick; the visible
        // words in the block are aria-hidden, so they are not read twice.
        Assert.Contains("<div role=\"status\" class=\"visually-hidden\">@(Slot.Preparing ? Text[\"PhotoPreparing\"].Value : null)</div>", field, StringComparison.Ordinal);
        Assert.Contains("class=\"photo-busy-words\" aria-hidden=\"true\"", field, StringComparison.Ordinal);
        // The block is 16:9 like the preview, and the stop button is a round 44 px button.
        var css = Text("wwwroot", "css", "share-dialog-and-recipe-list.css");
        Assert.Matches(@"\.loading-shape\.photo-busy \{[^}]*\baspect-ratio: 16 / 9;", css);
        Assert.Matches(@"\.round-button,\s*\.move-button \{[^}]*\bwidth: 44px;[^}]*\bheight: 44px;", Text("wwwroot", "css", "page-top-and-buttons.css"));
        // Under "reduce motion" the sweep is off, as for every loading shape.
        Assert.Matches(@"prefers-reduced-motion: reduce[^{]*\{[^}]*\.loading-shape::after \{[^}]*display: none;", Text("wwwroot", "css", "page-top-and-buttons.css"));
    }

    [Fact]
    public void PhotoField_AnAnswerThatIsNoLongerWanted_IsDroppedAndItsBytesFreed()
    {
        var field = Text("Components", "PhotoField.razor");

        // A newer pick, the stop button or a reset makes the answer stale: it is dropped and its bytes are freed.
        Assert.Contains("var slot = Slot;", field, StringComparison.Ordinal);
        Assert.Contains("if (!slot.IsCurrent(generation))", field, StringComparison.Ordinal);
        Assert.Contains("PhotoScript.Release(parts[0]);", field, StringComparison.Ordinal);
        Assert.Contains("Slot.CancelPick();", field, StringComparison.Ordinal);
        // The script call comes before the render that takes the input off the page: it reads the file first.
        var call = field.IndexOf("PhotoScript.PrepareAsync(InputId)", StringComparison.Ordinal);
        var begin = field.IndexOf("slot.BeginPick()", StringComparison.Ordinal);
        Assert.True(call >= 0 && begin > call, "the script call comes before the wait starts");
    }
}
