using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the "Shown as" line under the variation picker (docs/features/food-rules.md): it credits the maker of a
/// contributed variation. The client has no component tests, so the markup is read as text. How it behaves in a
/// browser is checked on a running app.
/// </summary>
public sealed class FoodShownAsMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Text(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path]));

    [Fact]
    public void TheLine_CreditsTheMakerOfAContributedVariation_AsPlainTextAfterTheName()
    {
        var state = Text("Pages", "RecipePage.State.cs");
        var page = Text("Pages", "RecipePage.razor");

        // The maker's name goes into the second placeholder, outside the name's own language span.
        Assert.Contains("Food[\"ShownAsBy\", NameInSentence.Mark, RecipeText.Author(Text, contributed.CreatorName)]", state, StringComparison.Ordinal);
        Assert.Contains("Food[\"ShownAs\", NameInSentence.Mark]", state, StringComparison.Ordinal);
        // With guests the line does not name the member's rules.
        Assert.Contains("Food[\"ShownAsGuestsBy\", NameInSentence.Mark, RecipeText.Author(Text, contributed.CreatorName)]", state, StringComparison.Ordinal);
        Assert.Contains("Food[\"ShownAsGuests\", NameInSentence.Mark]", state, StringComparison.Ordinal);
        Assert.Contains("Sentence=\"@ShownAsSentence\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCredit_ReadsInBothLanguages()
    {
        var english = ResourceTexts.Read("FoodStrings.resx");
        var dutch = ResourceTexts.Read("FoodStrings.nl.resx");

        Assert.Equal("Shown as {0} (by {1}) for your food rules", english["ShownAsBy"]);
        Assert.Equal("Getoond als {0} (door {1}) voor je voedselregels", dutch["ShownAsBy"]);
        Assert.Equal("Shown as {0} for the rules checked here", english["ShownAsGuests"]);
        Assert.Equal("Getoond als {0} voor de regels die hier gelden", dutch["ShownAsGuests"]);
        Assert.Equal("Shown as {0} (by {1}) for the rules checked here", english["ShownAsGuestsBy"]);
        Assert.Equal("Getoond als {0} (door {1}) voor de regels die hier gelden", dutch["ShownAsGuestsBy"]);
    }
}
