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
        var factory = Text("Components", "RecipeActionRowFactory.cs");

        Assert.Contains("RecipeActionRowFactory.Add", menu, StringComparison.Ordinal);
        Assert.Contains("wide: false", menu, StringComparison.Ordinal);
        var week = factory.IndexOf("new(\"week\"", StringComparison.Ordinal);
        var note = factory.IndexOf("if (!wide && showNote)", StringComparison.Ordinal);
        var canAdd = factory.IndexOf("if (canAdd)", StringComparison.Ordinal);
        Assert.True(week > 0 && note > week && canAdd > note);
        Assert.Contains("ShowNote=\"@(_notes?.Any(note => note.By is null) != true)\"", Text("Pages", "RecipePage.razor"), StringComparison.Ordinal);
    }

    // The page knows that the original is on screen by _source and _recipe being one object (RecipeText.LangOf,
    // RecipeEditor.StartCopy). A new _source for newer notes would break that: a copy of the original would get the wrong
    // language, and its text would lose its lang attribute.
    [Fact]
    public void NewerNotes_DoNotReplaceTheRecipe()
    {
        var pages = Directory.GetFiles(Path.Combine(Client, "Pages"))
            .Where(file => Path.GetFileName(file).StartsWith("RecipePage", StringComparison.Ordinal) || Path.GetFileName(file).StartsWith("CookingPage", StringComparison.Ordinal))
            .Select(File.ReadAllText)
            .ToList();

        Assert.All(pages, page => Assert.DoesNotMatch(@"_source\s*=\s*\w+ with\b", page));
        Assert.Contains(pages, page => page.Contains("_notes = answer.Notes;", StringComparison.Ordinal));
        // What builds a list entry gets the newer notes and ratings too.
        var actions = Text("Pages", "RecipePage.Actions.cs");
        Assert.Contains("var source = SourceWithNotesAndRatings;", actions, StringComparison.Ordinal);
        Assert.Contains("var source = SourceWithNotesAndRatings!;", actions, StringComparison.Ordinal);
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

        Assert.Contains("<form class=\"note-card no-pull-refresh no-print\"", section, StringComparison.Ordinal);
        Assert.Contains("_forGroups = own?.ForGroups ?? false;", section, StringComparison.Ordinal);
        Assert.Contains("@if (_hasGroups)", section, StringComparison.Ordinal);
        Assert.Contains("maxlength=\"@PersonalNoteRules.TextMax\"", section, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePencil_IsOffPaper_AndOffWithoutAConnection()
    {
        var section = Text("Components", "RecipeNoteSection.razor");

        Assert.Contains("class=\"round-button note-edit-button no-print\" @ref=\"_pencil\"", section, StringComparison.Ordinal);
        Assert.Contains("aria-disabled=\"@(Api.IsUnreachable ? \"true\" : null)\" aria-describedby=\"@OffNote\" @onclick=\"EditAsync\"", section, StringComparison.Ordinal);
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
