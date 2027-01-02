using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the admin's "Delete recipe" on the recipe page (docs/features/recipe-page.md). The client has no component
/// tests, so the markup is read as text. How it behaves in a browser is checked on a running app.
/// </summary>
public sealed class RecipeDeleteMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Text(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path]));

    [Fact]
    public void ADeletedRecipe_LeavesTheSearchResultsAndTheFindList()
    {
        var soup = new RecipeSummary(1, "Soup", RecipeTypes.Dinner, null, "Ben", false, false);
        var stew = soup with { Id = 2, Name = "Stew" };
        var find = new FindSearchState { All = [soup, stew], Results = [soup] };

        find.Remove(1);

        Assert.Equal([stew], find.All);
        Assert.Empty(find.Results!);
    }

    [Fact]
    public void TheMoreMenu_HasTheDeleteRow_OnlyWhenItShowsDelete()
    {
        var factory = Text("Components", "RecipeActionRowFactory.cs");
        var rows = Text("Components", "RecipeActionRows.razor");
        var topRow = Text("Components", "RecipeTopRow.razor");

        var condition = factory.IndexOf("if (showDelete)", StringComparison.Ordinal);
        var delete = factory.IndexOf("new(\"delete\"", StringComparison.Ordinal);
        Assert.True(condition > 0 && delete > condition);
        Assert.Contains("RecipeActionGroup.Danger, onDelete, NeedsConnection: true, Dialog: true", factory, StringComparison.Ordinal);
        Assert.Contains("case \"delete\":", rows, StringComparison.Ordinal);
        Assert.Contains("ShowDelete=\"CanDelete\" OnDelete=\"OnDelete\"", topRow, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRecipePage_HasTheQuestion_OnlyForTheAdminOnAPublishedRecipe()
    {
        var page = Text("Pages", "RecipePage.razor");
        var code = Text("Pages", "RecipePage.Delete.cs");

        Assert.Matches(@"@if \(CanDelete\)\s*\{\s*<DeleteRecipeDialog ", page);
        Assert.Contains("CanDelete=\"CanDelete\" OnDelete=\"AskDelete\"", page, StringComparison.Ordinal);
        Assert.Contains("private bool CanDelete => Account.IsAdmin && _recipe is { IsDraft: false };", code, StringComparison.Ordinal);
    }

    [Fact]
    public void DeleteDialog_RecipeName_HasItsOwnLanguage()
    {
        var dialog = Text("Components", "DeleteRecipeDialog.razor");
        var sheet = Text("Components", "Sheet.razor");

        Assert.Contains("TitleContent=\"@TitleContent\"", dialog, StringComparison.Ordinal);
        Assert.Contains("Sentence=\"@Text[\"DeleteDialogTitle\", NameInSentence.Mark]\"", dialog, StringComparison.Ordinal);
        Assert.Contains("Name=\"@RecipeName\" Lang=\"@Lang\"", dialog, StringComparison.Ordinal);
        Assert.Contains("@if (TitleContent is null)", sheet, StringComparison.Ordinal);
        Assert.Contains("Lang=\"@RecipeText.LangFor(Draft.Language)\"", Text("Pages", "Editor", "EditBasics.razor"), StringComparison.Ordinal);
        Assert.Contains("Lang=\"@TextLang\"", Text("Pages", "RecipePage.razor"), StringComparison.Ordinal);
    }
}
