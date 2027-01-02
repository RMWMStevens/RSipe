using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the editor's markup while a picked photo is made ready and while the page sends a photo
/// (docs/features/photos.md). The client has no component tests, so the markup is read as text.
/// </summary>
public sealed class EditorPhotoBusyMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Text(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path]));

    [Fact]
    public void EditorSaveButtons_WhileAPhotoIsMadeReady_StayOff()
    {
        var basics = Text("Pages", "Editor", "EditBasics.razor");
        Assert.Contains("aria-disabled=\"@(Busy || _deleting || PhotoBusy ? \"true\" : null)\"", basics, StringComparison.Ordinal);

        var ingredients = Text("Pages", "Editor", "EditIngredients.razor");
        Assert.Contains("aria-disabled=\"@(Busy || PhotoBusy ? \"true\" : null)\"", ingredients, StringComparison.Ordinal);

        var steps = Text("Pages", "Editor", "EditSteps.razor");
        // Save, Publish and Save as draft; Publish keeps its offline reason too.
        Assert.Equal(2, Count(steps, "aria-disabled=\"@(Busy || PhotoBusy ? \"true\" : null)\""));
        Assert.Contains("aria-disabled=\"@(Busy || Api.IsUnreachable || PhotoBusy ? \"true\" : null)\"", steps, StringComparison.Ordinal);
    }

    [Fact]
    public void EditorBackLinks_WhileAPhotoIsMadeReady_StayOn()
    {
        foreach (var page in new[] { "EditBasics.razor", "EditIngredients.razor", "EditSteps.razor" })
        {
            var lines = File.ReadAllLines(Path.Combine(Client, "Pages", "Editor", page));
            var back = lines.Where(line => line.Contains("<BackLink", StringComparison.Ordinal)).ToList();
            Assert.NotEmpty(back);
            Assert.All(back, line => Assert.DoesNotContain("aria-disabled", line, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void EditorNotices_WhileAPhotoIsMadeReady_StartNoSend()
    {
        var notices = Text("Components", "EditorNotices.razor");
        Assert.Contains("aria-disabled=\"@(PhotoBusy ? \"true\" : null)\"", notices, StringComparison.Ordinal);
        Assert.Contains("PhotoBusy=\"PhotoBusy\"", notices, StringComparison.Ordinal);

        var conflict = Text("Components", "ConflictChoice.razor");
        Assert.Contains("_busy || Api.IsUnreachable || PhotoBusy", conflict, StringComparison.Ordinal);

        // The handlers check too, because aria-disabled still lets a tap through to the code.
        var page = Text("Pages", "Editor", "EditorPage.cs");
        Assert.Contains("if (Busy || PhotoBusy)", page, StringComparison.Ordinal);
    }

    [Fact]
    public void EditorPages_WhileAPhotoIsSent_ShowTheLineUnderTheButtons()
    {
        foreach (var page in new[] { "EditBasics.razor", "EditIngredients.razor", "EditSteps.razor" })
        {
            var text = Text("Pages", "Editor", page);
            // The line sits in a status region that is always in the page, under the actions.
            var sending = text.IndexOf("<p class=\"note photo-line\">@Text[\"PhotoSending\"]</p>", StringComparison.Ordinal);
            Assert.True(sending >= 0, $"{page}: the sending line is there");
            var region = text[..sending].LastIndexOf("<div role=\"status\">", StringComparison.Ordinal);
            var actions = text.IndexOf("<div class=\"actions\">", StringComparison.Ordinal);
            Assert.True(actions >= 0 && region > actions && region < sending, $"{page}: the status region holds the line, after the buttons");
        }

        var css = Text("wwwroot", "css", "editor-fields-and-notices.css");
        Assert.Matches(@"\.photo-line \{[^}]*\btext-align: center;", css);
    }

    // A removal sends no photo, so the line stays away while the page deletes one.
    [Fact]
    public void ApplyPhotosAsync_WithOnlyARemoval_ShowsNoSendingLine()
    {
        var page = Text("Pages", "Editor", "EditorPage.cs");
        Assert.Contains("SendingPhoto = Editor.Dish.PickedHandle is not null || Editor.Box.PickedHandle is not null;", page, StringComparison.Ordinal);
    }

    // The package photo field shows only for a product: its wait holds the buttons only then.
    [Fact]
    public void PhotoBusy_WithABoxWaitForAnotherSource_StaysOff()
    {
        var page = Text("Pages", "Editor", "EditorPage.cs");
        Assert.Contains("Editor.Dish.Preparing || (Editor.Box.Preparing && Editor.Draft?.Source == SourceKind.Product)", page, StringComparison.Ordinal);
    }

    [Fact]
    public void EditorPages_WhileAPhotoIsMadeReady_ShowTheLineUnderTheButtons()
    {
        // Pages 2 and 3 show no photo field, so the wait's words show under the buttons.
        foreach (var page in new[] { "EditIngredients.razor", "EditSteps.razor" })
        {
            var text = Text("Pages", "Editor", page);
            var preparing = text.IndexOf("<p class=\"note photo-line\">@Text[\"PhotoPreparing\"]</p>", StringComparison.Ordinal);
            Assert.True(preparing >= 0, $"{page}: the preparing line is there");
            var region = text[..preparing].LastIndexOf("<div role=\"status\">", StringComparison.Ordinal);
            var actions = text.IndexOf("<div class=\"actions\">", StringComparison.Ordinal);
            Assert.True(actions >= 0 && region > actions && region < preparing, $"{page}: the status region holds the line, after the buttons");
        }
    }

    [Fact]
    public void SourceChange_AwayFromProduct_CancelsTheHiddenBoxPick()
    {
        var basics = Text("Pages", "Editor", "EditBasics.razor");

        Assert.Contains("@onchange=\"() => SourceChanged(kind)\"", basics, StringComparison.Ordinal);
        Assert.Contains("Editor.Box.CancelPick();", basics, StringComparison.Ordinal);
    }

    private static int Count(string text, string value) => text.Split(value, StringSplitOptions.None).Length - 1;
}
