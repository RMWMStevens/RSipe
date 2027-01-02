using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the "Make my own version" row, the sheet that asks about variations and the "Based on" line. The client has no
/// component tests, so the markup is read as text. How it behaves in a browser is checked on a running app.
/// </summary>
public sealed class RecipeCopyMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Text(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path])).ReplaceLineEndings("\n");

    [Fact]
    public void TheCopyRow_IsTheLastOfTheRowsForAnotherMembersRecipe()
    {
        var menu = Text("Components", "RecipeAddMenu.razor");
        var column = Text("Components", "RecipeActionColumn.razor");
        var factory = Text("Components", "RecipeActionRowFactory.cs");
        var topRow = Text("Components", "RecipeTopRow.razor");

        // The menu shows for a published recipe the server still has, or one made on this device, which is the member's own.
        Assert.Contains("@if ((!Recipe.IsDraft && !Gone) || Recipe.Id < 0)", topRow, StringComparison.Ordinal);
        Assert.Contains("CanAdd=\"@(!Recipe.IsMine)\"", topRow, StringComparison.Ordinal);
        Assert.Contains("RecipeActionRowFactory.Add", menu, StringComparison.Ordinal);
        Assert.Contains("RecipeActionRowFactory.Add", column, StringComparison.Ordinal);

        var note = factory.IndexOf("if (!wide && showNote)", StringComparison.Ordinal);
        var canAdd = factory.IndexOf("if (canAdd)", StringComparison.Ordinal);
        var variation = factory.IndexOf("new(\"variation\"", StringComparison.Ordinal);
        var copy = factory.IndexOf("new(\"copy\"", StringComparison.Ordinal);
        var wideNote = factory.IndexOf("if (wide && showNote)", StringComparison.Ordinal);
        Assert.True(note > 0 && canAdd > note && variation > canAdd && copy > variation && wideNote > copy);
        // The phone has Note before these rows and Copy last; the wide column moves Note after them.
        Assert.DoesNotContain("NeedsConnection", factory[variation..copy], StringComparison.Ordinal);
    }

    [Fact]
    public void TheSheet_ShowsOnlyForAnotherMembersRecipeWithVariations_WithNothingTicked()
    {
        var page = Text("Pages", "RecipePage.razor");
        var actions = Text("Pages", "RecipePage.Actions.cs");
        var sheet = Text("Components", "CopyVariationsDialog.razor");

        Assert.Contains("@if (!recipe.IsMine && recipe.Variations.Count > 0)", page, StringComparison.Ordinal);
        Assert.Contains("if (_recipe!.Variations.Count > 0)", actions, StringComparison.Ordinal);
        Assert.Contains("<Sheet Id=\"@DialogId\"", sheet, StringComparison.Ordinal);
        Assert.Contains("_picked.Clear();", sheet, StringComparison.Ordinal);
        Assert.Contains("<label class=\"check\">", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLine_SitsUnderTheSource_AndIsPlainInTheEditor()
    {
        var page = Text("Pages", "RecipePage.razor");
        var editor = Text("Pages", "Editor", "EditBasics.razor");

        var source = page.IndexOf("<SourceBadge ", StringComparison.Ordinal);
        var line = page.IndexOf("<BasedOnLine BasedOn=\"basedOn\" />", StringComparison.Ordinal);
        var description = page.IndexOf("class=\"recipe-description\"", StringComparison.Ordinal);
        Assert.True(source > 0 && line > source && description > line);
        Assert.Contains("<BasedOnLine BasedOn=\"basedOn\" Plain />", editor, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLine_IsAPillToTheOriginal_ThatWrapsAndPrintsAsText()
    {
        var line = Text("Components", "BasedOnLine.razor");
        var css = Text("wwwroot", "css", "search-and-recipe-page.css");
        var print = Text("wwwroot", "css", "print.css");

        Assert.Contains("<a class=\"source-badge based-on\" href=\"recipes/@id\">", line, StringComparison.Ordinal);
        Assert.Contains("RecipeText.Author(Text, BasedOn.AuthorName)", line, StringComparison.Ordinal);
        Assert.Contains(".based-on {\n    padding-block: 0.25rem;\n    overflow-wrap: anywhere;\n}", css, StringComparison.Ordinal);
        // Paper keeps the line: it is not left out, and the pill is flattened to text with the source's.
        Assert.DoesNotContain("no-print", line, StringComparison.Ordinal);
        Assert.Contains(".source-badge,\na.source-badge:hover {\n    min-height: 0;\n    padding: 0;\n    border: 0;", print, StringComparison.Ordinal);
    }
}
