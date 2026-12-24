using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the sheet and on the pages that close one themselves. The client has no component tests, so the markup is
/// read as text. How it behaves in a browser is checked on a running app.
/// </summary>
public sealed class SheetMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Text(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path])).ReplaceLineEndings("\n");

    [Fact]
    public void ATapBesideAForm_DoesNotCloseIt()
    {
        var sheet = Text("Components", "Sheet.razor");

        Assert.Contains("@onclick=\"Beside\"", sheet, StringComparison.Ordinal);
        Assert.Contains("<div class=\"sheet-box\" @onclick:stopPropagation=\"true\">", sheet, StringComparison.Ordinal);
        Assert.Contains("if (!Form)\n        {\n            Close();", sheet, StringComparison.Ordinal);
    }

    // The read takes the removed meal's sheet off the page: a focus on the title before that is lost.
    [Fact]
    public void ARemovedMeal_GivesTheTitleTheFocusAfterTheRead()
    {
        var page = Text("Pages", "WeekPage.razor");
        var removed = page[page.IndexOf("private async Task RemovedAsync(", StringComparison.Ordinal)..];

        var read = removed.IndexOf("await ReadMealsAsync();", StringComparison.Ordinal);
        var focus = removed.IndexOf("_focusTitle = true;", StringComparison.Ordinal);

        Assert.True(read > 0 && focus > read);
    }

    // While the sheet is open, the button behind it is inert: a focus call in the same event does nothing.
    [Theory]
    [InlineData("WeekMealRow.razor", "_editButton")]
    [InlineData("WeekShopButton.razor", "_button")]
    [InlineData("RecipeWeekAdd.razor", "OnClosed")]
    [InlineData("RecipeRatingSection.razor", "_pill")]
    [InlineData("CookedButton.razor", "_button")]
    public void AClosedSheet_GivesTheFocusBackAfterTheRender(string component, string target)
    {
        var text = Text("Components", component);
        var call = target == "OnClosed" ? "await OnClosed.InvokeAsync();" : $"await {target}.FocusAsync();";

        var afterRender = text.IndexOf("protected override async Task OnAfterRenderAsync(", StringComparison.Ordinal);
        var focus = text.IndexOf(call, StringComparison.Ordinal);

        Assert.True(afterRender > 0 && focus > afterRender);
        Assert.Equal(focus, text.LastIndexOf(call, StringComparison.Ordinal));
        Assert.DoesNotContain("}\n\n", text[afterRender..focus], StringComparison.Ordinal);
    }
}
