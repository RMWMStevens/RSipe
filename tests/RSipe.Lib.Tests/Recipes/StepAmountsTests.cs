using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class StepAmountsTests
{
    private const char SoftHyphen = (char)0x00AD;

    private static readonly IngredientName ChickenName = new(1, "kippendij", null, "chicken thigh", "chicken thighs");
    private static readonly IngredientName OnionName = new(2, "ui", "uien", "onion", "onions");
    private static readonly IngredientName GarlicName = new(3, "knoflook", null, "garlic", null);
    private static readonly IngredientName SaltName = new(4, "zout", null, "salt", null);

    private static RecipeIngredientLine Line(IngredientName ingredient, decimal? amount, Unit unit = Unit.None, string? section = null) =>
        new(amount, unit, ingredient, section, null, false);

    private static StepAmounts Of(string[] steps, params RecipeIngredientLine[] lines) => StepAmounts.Of(steps, lines);

    private static string Joined(IReadOnlyList<StepPiece> pieces) => string.Concat(pieces.Select(piece => piece.Text));

    [Fact]
    public void Of_TheFirstMentionGetsTheAmount_TheTextBeforeAndAfterStaysApart()
    {
        var chicken = Line(ChickenName, 900, Unit.Gram);
        var onion = Line(OnionName, 1.5m);

        var amounts = Of(["Snijd de kippendij in blokjes en de ui fijn."], chicken, onion);

        Assert.Equal(["Snijd de kippendij", " in blokjes en de ui", " fijn."], amounts[1].Select(piece => piece.Text));
        Assert.Equal([chicken], amounts[1][0].Lines);
        Assert.Equal([onion], amounts[1][1].Lines);
        Assert.Empty(amounts[1][2].Lines);
        Assert.True(amounts.ShowsAmounts);
    }

    [Fact]
    public void Of_AnIngredientNamedAgain_ShowsNoSecondAmount_InTheSameStepOrALaterOne()
    {
        var onion = Line(OnionName, 2);

        var amounts = Of(["Snijd de ui. Bak de ui.", "Voeg de uien toe."], onion);

        Assert.Equal(2, amounts[1].Count);
        Assert.Equal("Snijd de ui", amounts[1][0].Text);
        Assert.Equal([onion], amounts[1][0].Lines);
        Assert.Equal(". Bak de ui.", amounts[1][1].Text);
        Assert.Single(amounts[2]);
        Assert.Empty(amounts[2][0].Lines);
    }

    [Fact]
    public void Of_TheFirstMentionIsTheFirstInTheOrderOfTheSteps()
    {
        var onion = Line(OnionName, 2);

        var amounts = Of(["Verwarm de oven.", "Snijd de ui.", "Bak de ui."], onion);

        Assert.Empty(amounts[1][0].Lines);
        Assert.Equal([onion], amounts[2][0].Lines);
        Assert.Empty(amounts[3].SelectMany(piece => piece.Lines));
    }

    [Fact]
    public void Of_AnIngredientOnSeveralLines_ShowsEachLineInTheListsOrder()
    {
        var first = Line(GarlicName, 3, Unit.None, "Marinade");
        var second = Line(GarlicName, 1.5m, Unit.None, "Saus");

        var amounts = Of(["Pers de knoflook."], first, Line(OnionName, 1), second);

        Assert.Equal([first, second], amounts[1][0].Lines);
    }

    [Fact]
    public void Of_ALineWithoutAnAmount_IsLeftOut_AndAnIngredientWithNoAmountShowsNoBrackets()
    {
        var withAmount = Line(GarlicName, 2);
        var salt = Line(SaltName, null);

        var amounts = Of(["Voeg zout en knoflook toe."], salt, withAmount, Line(GarlicName, null));

        Assert.Equal([withAmount], amounts[1].SelectMany(piece => piece.Lines));
        Assert.Equal("Voeg zout en knoflook", amounts[1][0].Text);
        Assert.Single(amounts[1], piece => piece.Lines.Count > 0);
    }

    [Fact]
    public void Of_AnIngredientWithNoAmount_UsesUpItsFirstMention()
    {
        var amounts = Of(["Voeg zout toe.", "Meer zout."], Line(SaltName, null));

        Assert.False(amounts.ShowsAmounts);
        Assert.Single(amounts[1]);
        Assert.Single(amounts[2]);
    }

    [Fact]
    public void Of_JoiningTheTextOfThePieces_GivesTheStepTextBack()
    {
        var steps = new[]
        {
            "Snijd de ui en de knoflook.\nBak de <b>ui</b> kort.",
            "",
            "  Dubbele   spaties," + SoftHyphen + "zacht, ß en de kippendij ",
            "Ui",
        };

        var amounts = Of(steps, Line(OnionName, 1), Line(GarlicName, 2), Line(ChickenName, 300, Unit.Gram));

        for (var number = 1; number <= steps.Length; number++)
        {
            Assert.Equal(steps[number - 1], Joined(amounts[number]));
        }
    }

    [Fact]
    public void Of_NoIngredients_OrNoSteps_ShowsNothing()
    {
        var plain = Of(["Snijd de ui."]);
        var none = Of([], Line(OnionName, 1));

        Assert.False(plain.ShowsAmounts);
        Assert.Equal("Snijd de ui.", Assert.Single(plain[1]).Text);
        Assert.False(none.ShowsAmounts);
    }

    [Fact]
    public void Of_TheSameNameForTwoIngredients_BothAmountsFollowIt()
    {
        var other = new IngredientName(9, "ui", null, null, null);
        var a = Line(OnionName, 1);
        var b = Line(other, 2);

        var amounts = Of(["Snijd de ui."], a, b);

        Assert.Equal([a, b], amounts[1][0].Lines);
        Assert.Equal("Snijd de ui.", Joined(amounts[1]));
    }

    [Fact]
    public void Of_ASharedNameAfterOneIngredientWasNamed_ShowsOnlyTheOtherIngredientsAmount()
    {
        var other = new IngredientName(9, "ui", null, null, null);
        var a = Line(OnionName, 1);
        var b = Line(other, 2);

        var amounts = Of(["Chop the onion.", "Snijd de ui."], a, b);

        Assert.Equal([a], amounts[1][0].Lines);
        Assert.Equal("Snijd de ui", amounts[2][0].Text);
        Assert.Equal([b], amounts[2][0].Lines);
    }
}
