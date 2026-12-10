using RSipe.Lib.Globalization;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;
using static RSipe.Lib.Tests.Shopping.ShoppingKit;

namespace RSipe.Lib.Tests.Shopping;

public sealed class ShoppingLineTextTests
{
    private static ShoppingAmount[] Amounts(params (decimal, Unit)[] amounts) =>
        [.. amounts.Select(amount => new ShoppingAmount(amount.Item1, amount.Item2))];

    [Theory]
    [InlineData(1, "1 onion")]
    [InlineData(1.5, "1½ onions")]
    [InlineData(3, "3 onions")]
    public void Of_ACountTakesThePluralFromTheAmount(double amount, string expected)
    {
        var text = ShoppingLineText.Of(Onion, Amounts(((decimal)amount, Unit.Piece)), "en", AppCultures.English(), UnitAfter);

        Assert.Equal(expected, text);
    }

    [Fact]
    public void Of_ANumberFollowsTheCulture()
    {
        var english = ShoppingLineText.Of(Chicken, Amounts((1500, Unit.Gram)), "en", AppCultures.English(), UnitAfter);
        var dutch = ShoppingLineText.Of(Chicken, Amounts((1500, Unit.Gram)), "nl", AppCultures.Dutch(), UnitAfter);

        Assert.Equal("1.5 kg chicken breast", english);
        Assert.Equal("1,5 kg kipfilet", dutch);
    }

    [Fact]
    public void Of_GramsBelow1000StayGrams_AndTheThousandIsTheLimit()
    {
        Assert.Equal("999 g chicken breast", ShoppingLineText.Of(Chicken, Amounts((999, Unit.Gram)), "en", AppCultures.English(), UnitAfter));
        Assert.Equal("1 kg chicken breast", ShoppingLineText.Of(Chicken, Amounts((1000, Unit.Gram)), "en", AppCultures.English(), UnitAfter));
    }

    [Fact]
    public void Of_NoAmounts_GivesTheSingularNameAlone()
    {
        Assert.Equal("onion", ShoppingLineText.Of(Onion, [], "en", AppCultures.English(), UnitAfter));
        Assert.Equal("ui", ShoppingLineText.Of(Onion, [], "nl", AppCultures.Dutch(), UnitAfter));
    }

    [Fact]
    public void Of_FallsBackToTheOtherLanguageWhenTheNameIsMissing()
    {
        var dutchOnly = new IngredientName(9, "kaneel", null, null, null);

        Assert.Equal("2 tsp kaneel", ShoppingLineText.Of(dutchOnly, Amounts((2, Unit.Teaspoon)), "en", AppCultures.English(), UnitAfter));
    }

    [Fact]
    public void Export_IsOneLinePerItemInTheOrderGiven_WithNoHeadingsBulletsOrNotes()
    {
        var result = Sum([Recipe(1, "Pasta", 4, 4,
            Line(Onion, 3, Unit.Piece), Line(Onion, 100, Unit.Gram), Line(Banana, 3, Unit.Piece),
            Line(Chicken, 500, Unit.Gram, SupermarketSection.MeatFishVegetarian) with { Note = "in cubes", Section = "For the sauce" })]);

        var text = ShoppingLineText.Export(result.Lines, "en", AppCultures.English(), UnitAfter);

        Assert.Equal("3 bananas\n3 onions + 100 g\n500 g chicken breast", text);
    }

    [Fact]
    public void Export_AnEmptyListIsEmptyText()
    {
        Assert.Equal("", ShoppingLineText.Export([], "en", AppCultures.English(), UnitAfter));
    }
}
