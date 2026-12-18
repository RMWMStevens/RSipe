using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

// The recipes are synthetic.
public sealed class RecipeLanguagesTests
{
    [Theory]
    [InlineData("nl", "nl")]
    [InlineData("nl-NL", "nl")]
    [InlineData("NL_be", "nl")]
    [InlineData("Dutch", "nl")]
    [InlineData(" Nederlands ", "nl")]
    [InlineData("en", "en")]
    [InlineData("en-US", "en")]
    [InlineData("English", "en")]
    [InlineData("de", null)]
    [InlineData("fr-FR", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void FromTag_GivesTheAppsCodeOrNull(string? tag, string? expected) =>
        Assert.Equal(expected, RecipeLanguages.FromTag(tag));

    [Theory]
    [InlineData("nl", true)]
    [InlineData("en", true)]
    [InlineData("NL", false)]
    [InlineData("de", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsValid_OnlyTheTwoCodes(string? language, bool expected) =>
        Assert.Equal(expected, RecipeLanguages.IsValid(language));

    [Theory]
    [InlineData("nl", "en", "nl")]
    [InlineData("en", "nl", "en")]
    [InlineData("en", "en", null)]
    [InlineData("de", "en", null)]
    [InlineData(null, "en", null)]
    public void OtherThan_OnlyAStoredLanguageThatIsNotThePages(string? written, string page, string? expected) =>
        Assert.Equal(expected, RecipeLanguages.OtherThan(written, page));

    [Fact]
    public void Guess_DutchSteps_IsDutch() =>
        Assert.Equal("nl", RecipeLanguages.Guess(["Snijd de ui en doe hem in een pan.", "Voeg de rijst toe en kook tot de rijst gaar is.", "Breng op smaak met zout en peper."]));

    [Fact]
    public void Guess_EnglishSteps_IsEnglish() =>
        Assert.Equal("en", RecipeLanguages.Guess(["Cut the onion and add it to the pan.", "Stir in the rice and cook until tender.", "Season with salt and pepper."]));

    [Fact]
    public void Guess_DutchWithAFewEnglishWords_StaysDutch() =>
        Assert.Equal("nl", RecipeLanguages.Guess(["Snijd de ui, voeg de rijst toe en kook de rijst met de saus.", "Serve warm met een salade."]));

    [Fact]
    public void Guess_DutchOf_IsNotTakenForEnglish() =>
        // "of" means "or" in Dutch: a Dutch text with it still counts only the words that one language uses.
        Assert.Equal("nl", RecipeLanguages.Guess(["Doe de boter of de olie in een pan en voeg de ui toe."]));

    [Fact]
    public void Guess_TooFewKnownWords_IsNull() =>
        Assert.Null(RecipeLanguages.Guess(["200 g bloem", "2 eieren", "Bakken."]));

    [Fact]
    public void Guess_BothLanguagesClose_IsNull() =>
        Assert.Null(RecipeLanguages.Guess(["Voeg de rijst toe.", "Add the rice and the onion."]));

    [Fact]
    public void Guess_FrenchSteps_IsNull() =>
        // "de" and "en" are Dutch words too: four of them would make this Dutch, without the French words.
        Assert.Null(RecipeLanguages.Guess(["Mettre de la farine en bol et mélanger de la crème en dessous."]));

    [Fact]
    public void Guess_DutchWithOneFrenchWord_StaysDutch() =>
        Assert.Equal("nl", RecipeLanguages.Guess(["Doe de saus van Le Creuset in een kom en roer tot de saus gaar is."]));

    [Fact]
    public void Guess_NoText_IsNull() =>
        Assert.Null(RecipeLanguages.Guess([]));
}
