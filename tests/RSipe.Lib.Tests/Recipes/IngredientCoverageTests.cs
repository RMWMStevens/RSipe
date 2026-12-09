using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class IngredientCoverageTests
{
    private static readonly CoverageIngredient Onion = CoverageIngredient.Of(new IngredientName(1, "ui", "uien", "onion", "onions"));
    private static readonly CoverageIngredient Garlic = CoverageIngredient.Of(new IngredientName(2, "knoflook", null, "garlic", null));
    private static readonly CoverageIngredient RedOnion = CoverageIngredient.Of(new IngredientName(3, "rode ui", "rode uien", "red onion", "red onions"));
    private static readonly CoverageIngredient Pepper = CoverageIngredient.Of(new IngredientName(4, "paprika", "paprika's", "bell pepper", "bell peppers"));

    private static IReadOnlyList<string> Missing(CoverageIngredient[] ingredients, params string[] steps) =>
        IngredientCoverage.Missing(ingredients, steps);

    [Theory]
    [InlineData("Snijd de ui fijn.")]
    [InlineData("Snijd de uien fijn.")]
    [InlineData("Chop the onion.")]
    [InlineData("Chop the onions.")]
    public void Missing_NameInEitherLanguageAndEitherForm_IsCovered(string step)
    {
        Assert.Empty(Missing([Onion], step));
    }

    [Fact]
    public void Missing_NameInNoStep_IsReportedByKey()
    {
        Assert.Equal([Garlic.Key], Missing([Onion, Garlic], "Snijd de ui."));
    }

    [Fact]
    public void Missing_KeepsTheOrderOfTheIngredients()
    {
        Assert.Equal([Onion.Key, Garlic.Key, Pepper.Key], Missing([Onion, Garlic, Pepper], "Rijst koken."));
    }

    [Fact]
    public void Missing_NoSteps_EveryIngredientIsMissing()
    {
        Assert.Equal([Onion.Key], Missing([Onion]));
    }

    [Fact]
    public void Missing_NoIngredients_IsEmpty()
    {
        Assert.Empty(Missing([], "Rijst koken."));
    }

    [Fact]
    public void Missing_NameInAnotherStep_IsCovered()
    {
        Assert.Empty(Missing([Onion, Garlic], "Snijd de ui.", "Bak de knoflook."));
    }

    [Theory]
    [InlineData("SNIJD DE UI")]
    [InlineData("Ui,")]
    [InlineData("(ui)")]
    [InlineData("ui.")]
    [InlineData("de ui; de knoflook")]
    public void Missing_CaseAndPunctuationAroundAName_DoNotCount(string step)
    {
        Assert.Empty(Missing([Onion], step));
    }

    [Theory]
    [InlineData("Uit de oven halen.")]
    [InlineData("Voeg lente-ui toe.")]
    [InlineData("Bak de uitjes.")]
    [InlineData("Bak de ui-ringen.")]
    [InlineData("Pak de ui's.")]
    [InlineData("Duik in de ui2 pan.")]
    public void Missing_NameOnlyPartOfAWord_IsNotCovered(string step)
    {
        Assert.Equal([Onion.Key], Missing([Onion], step));
    }

    [Theory]
    [InlineData("Snijd de paprika's.")]
    [InlineData("Snijd de paprika’s.")]
    public void Missing_ApostropheInsideAWord_BelongsToTheWord(string step)
    {
        Assert.Empty(Missing([Pepper], step));
    }

    [Fact]
    public void Missing_ApostropheFormsOfTheSameLetter_Match()
    {
        var typed = CoverageIngredient.New("paprika’s");

        Assert.Empty(Missing([typed], "Snijd de paprika's."));
    }

    [Fact]
    public void Missing_QuoteAroundAName_IsNotPartOfTheWord()
    {
        Assert.Empty(Missing([Onion], "Dit heet 'ui' en \"ui\"."));
    }

    [Theory]
    [InlineData("Wat rode uien!")]
    [InlineData("Gebruik RODE   UI.")]
    [InlineData("Use a red onion.")]
    public void Missing_NameOfSeveralWords_MatchesAsAPhrase(string step)
    {
        Assert.Empty(Missing([RedOnion], step));
    }

    [Fact]
    public void Missing_WordsOfAPhraseApart_AreNotCovered()
    {
        Assert.Equal([RedOnion.Key], Missing([RedOnion], "Een rode paprika en een ui."));
    }

    [Fact]
    public void Missing_AccentsAndCase_DoNotCount()
    {
        var cream = CoverageIngredient.New("Crème fraîche");

        Assert.Empty(Missing([cream], "Roer de CREME FRAICHE erdoor."));
    }

    [Fact]
    public void Missing_OverlappingNames_TheLongestWins()
    {
        // "rode ui" is a mention of the red onion only: the plain onion needs its own word.
        Assert.Equal([Onion.Key], Missing([Onion, RedOnion], "Snijd de rode ui."));
        Assert.Empty(Missing([Onion, RedOnion], "Snijd de rode ui en de ui."));
    }

    [Fact]
    public void Missing_ShorterNameBeforeTheLongerOne_StillLetsTheLongerWin()
    {
        Assert.Equal([Onion.Key], Missing([RedOnion, Onion], "Snijd de rode ui."));
    }

    [Fact]
    public void Missing_SameNameForTwoIngredients_OneMentionCoversBoth()
    {
        var other = CoverageIngredient.New("ui");

        Assert.Empty(Missing([Onion, other], "Snijd de ui."));
    }

    [Fact]
    public void Missing_SameIngredientOnTwoLines_CountsOnce()
    {
        Assert.Equal([Garlic.Key], Missing([Onion, Garlic, Onion], "Snijd de ui."));
    }

    [Fact]
    public void Missing_NewIngredient_IsFoundByItsTypedName()
    {
        var ginger = CoverageIngredient.New("Verse gember");

        Assert.Equal([ginger.Key], Missing([ginger], "Snijd de gember."));
        Assert.Empty(Missing([ginger], "Rasp de verse gember."));
    }

    [Fact]
    public void Missing_NewIngredientTypedTwiceInOtherCase_IsTheSameIngredient()
    {
        Assert.Equal(CoverageIngredient.New("Gember").Key, CoverageIngredient.New("  gember ").Key);
    }

    [Fact]
    public void Missing_IngredientWithoutLettersOrDigits_NeverCountsAsMissing()
    {
        var salt = CoverageIngredient.New("🧂");
        var nameless = CoverageIngredient.New("  ");

        Assert.Empty(Missing([salt, nameless], "Alles in de pan."));
    }

    [Fact]
    public void Missing_LongStep_IsChecked()
    {
        var step = string.Concat(Enumerable.Repeat("bak en roer ", 200)) + "de knoflook";

        Assert.Empty(Missing([Garlic], step));
    }
}
