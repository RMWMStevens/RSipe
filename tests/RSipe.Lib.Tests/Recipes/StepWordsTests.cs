using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class StepWordsTests
{
    private static readonly CoverageIngredient RedOnion = CoverageIngredient.Of(new IngredientName(3, "rode ui", "rode uien", "red onion", "red onions"));

    private static readonly WordSwap[] Tomato = [new("tomatoe", "tomato"), new("tomatoes", "tomatoes")];

    [Theory]
    [InlineData("Chop the tomatoe.", "Chop the tomato.")]
    [InlineData("Tomatoe soup, then tomatoe.", "Tomato soup, then tomato.")]
    [InlineData("Chop 2 tomatoes.", "Chop 2 tomatoes.")]
    public void Replace_WholeWord_IgnoresCase_AndKeepsTheCapitalOfASentenceStart(string text, string expected)
    {
        Assert.Equal(expected, StepWords.Replace(text, Tomato, []));
    }

    [Fact]
    public void Replace_PartOfAnotherWord_IsLeftAlone()
    {
        Assert.Equal("Add tomatoeish paste.", StepWords.Replace("Add tomatoeish paste.", Tomato, []));
    }

    [Fact]
    public void Replace_IgnoresAccents_AndKeepsTheRestOfTheText()
    {
        WordSwap[] swaps = [new("crème fraîche", "sour cream")];

        Assert.Equal("Stir in the sour cream, then serve.", StepWords.Replace("Stir in the creme fraiche, then serve.", swaps, []));
    }

    [Fact]
    public void Replace_APhraseOfAnotherIngredientOfTheRecipe_KeepsItsWords()
    {
        WordSwap[] swaps = [new("onion", "shallot")];

        Assert.Equal("Fry the red onion and the shallot.", StepWords.Replace("Fry the red onion and the onion.", swaps, [RedOnion]));
    }

    [Fact]
    public void Replace_OnlyACapitalDifference_ChangesNothing()
    {
        Assert.Equal("Chop the Tomato.", StepWords.Replace("Chop the Tomato.", [new WordSwap("tomato", "Tomato")], []));
    }

    [Fact]
    public void Replace_NoMatch_ReturnsTheSameText()
    {
        Assert.Equal("Boil the rice.", StepWords.Replace("Boil the rice.", Tomato, []));
    }
}
