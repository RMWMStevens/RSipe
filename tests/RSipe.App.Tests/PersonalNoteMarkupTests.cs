using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the personal note's markup (docs/features/personal-notes.md). The client has no component tests, so the markup
/// is read as text. How it behaves in a browser is checked on a running app.
/// </summary>
public sealed class PersonalNoteMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Text(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path]));

    [Fact]
    public void TheMenuRow_SitsUnderTheWeekRow_WhileThereIsNoOwnNote()
    {
        var menu = Text("Components", "RecipeAddMenu.razor");

        var week = menu.IndexOf("@Words[\"Add\"]", StringComparison.Ordinal);
        var note = menu.IndexOf("@Notes[\"Add\"]", StringComparison.Ordinal);
        Assert.True(week > 0 && note > week && note < menu.IndexOf("@if (CanAdd)", StringComparison.Ordinal));
        Assert.Contains("@if (ShowNote)", menu[week..note], StringComparison.Ordinal);
        Assert.Contains("ShowNote=\"@(_source?.Notes?.Any(note => note.By is null) != true)\"", Text("Pages", "RecipePage.razor"), StringComparison.Ordinal);
    }

    [Fact]
    public void TheSection_IsForAPublishedRecipe_UnderTheDescription()
    {
        var page = Text("Pages", "RecipePage.razor");

        var description = page.IndexOf("class=\"recipe-description\"", StringComparison.Ordinal);
        var section = page.IndexOf("<RecipeNoteSection", StringComparison.Ordinal);
        Assert.True(description > 0 && section > description && section < page.IndexOf("class=\"recipe-body\"", StringComparison.Ordinal));
        Assert.Contains("@if (!recipe.IsDraft && recipe.Id > 0)", page[description..section], StringComparison.Ordinal);
    }

    [Fact]
    public void TheForm_HoldsUpAnUpdate_StartsAtOnlyMe_AndStaysOffPaper()
    {
        var section = Text("Components", "RecipeNoteSection.razor");

        Assert.Contains("<form class=\"own-note no-pull-refresh no-print\"", section, StringComparison.Ordinal);
        Assert.Contains("_forGroups = own?.ForGroups ?? false;", section, StringComparison.Ordinal);
        Assert.Contains("@if (_hasGroups)", section, StringComparison.Ordinal);
        Assert.Contains("maxlength=\"@PersonalNoteRules.TextMax\"", section, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePencil_IsOffPaper_AndOffWithoutAConnection()
    {
        var section = Text("Components", "RecipeNoteSection.razor");

        Assert.Contains("class=\"round-button no-print\" @ref=\"_pencil\"", section, StringComparison.Ordinal);
        Assert.Contains("aria-disabled=\"@(Api.IsUnreachable ? \"true\" : null)\" @onclick=\"EditAsync\"", section, StringComparison.Ordinal);
    }

    [Fact]
    public void CookingMode_ShowsTheNotesAboveTheIngredients_WithoutButtons()
    {
        var page = Text("Pages", "CookingPage.razor");

        var notes = page.IndexOf("<NoteList Notes=\"notes\" />", StringComparison.Ordinal);
        Assert.True(notes > 0 && page.IndexOf("<CookingIngredients Lang", notes, StringComparison.Ordinal) > notes);
        Assert.DoesNotContain("<button", Text("Components", "NoteCard.razor"), StringComparison.Ordinal);
        Assert.DoesNotContain("<button", Text("Components", "NoteList.razor"), StringComparison.Ordinal);
    }

    [Fact]
    public void Paper_CallsTheOwnNoteNote_AndLeavesOutWhoReadsIt()
    {
        var card = Text("Components", "NoteCard.razor");

        Assert.Contains("<span class=\"no-print\">@Words[\"Yours\"]</span><span class=\"print-only\">@Words[\"OnPaper\"]</span>", card, StringComparison.Ordinal);
        Assert.Contains("<p class=\"note no-print\">@Words[Note.ForGroups", card, StringComparison.Ordinal);
    }
}
