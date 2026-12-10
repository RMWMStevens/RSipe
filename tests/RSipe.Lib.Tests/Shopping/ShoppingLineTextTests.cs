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
    public void Of_ACount_TakesThePluralFromTheAmount(double amount, string expected)
    {
        var text = ShoppingLineText.Of(Onion, Amounts(((decimal)amount, Unit.Piece)), "en", AmountIn(AppCultures.English()));

        Assert.Equal(expected, text);
    }

    [Fact]
    public void Of_ANumber_FollowsTheCulture()
    {
        var english = ShoppingLineText.Of(Chicken, Amounts((1500, Unit.Gram)), "en", AmountIn(AppCultures.English()));
        var dutch = ShoppingLineText.Of(Chicken, Amounts((1500, Unit.Gram)), "nl", AmountIn(AppCultures.Dutch()));

        Assert.Equal("1.5 kg chicken breast", english);
        Assert.Equal("1,5 kg kipfilet", dutch);
    }

    [Fact]
    public void Of_Grams_StayGramsBelow1000AndTheThousandIsTheLimit()
    {
        Assert.Equal("999 g chicken breast", ShoppingLineText.Of(Chicken, Amounts((999, Unit.Gram)), "en", AmountIn(AppCultures.English())));
        Assert.Equal("1 kg chicken breast", ShoppingLineText.Of(Chicken, Amounts((1000, Unit.Gram)), "en", AmountIn(AppCultures.English())));
    }

    [Fact]
    public void Of_NoAmounts_GivesTheSingularNameAlone()
    {
        Assert.Equal("onion", ShoppingLineText.Of(Onion, [], "en", AmountIn(AppCultures.English())));
        Assert.Equal("ui", ShoppingLineText.Of(Onion, [], "nl", AmountIn(AppCultures.Dutch())));
    }

    [Fact]
    public void Of_ANameMissingInTheLanguage_FallsBackToTheOtherLanguage()
    {
        var dutchOnly = new IngredientName(9, "kaneel", null, null, null);

        Assert.Equal("2 tsp kaneel", ShoppingLineText.Of(dutchOnly, Amounts((2, Unit.Teaspoon)), "en", AmountIn(AppCultures.English())));
    }

    [Fact]
    public void Export_ALongList_IsOneLinePerItemInTheOrderGivenWithNoHeadingsBulletsOrNotes()
    {
        var result = Sum([Recipe(1, "Pasta", 4, 4,
            Line(Onion, 3, Unit.Piece), Line(Onion, 100, Unit.Gram), Line(Banana, 3, Unit.Piece),
            Line(Chicken, 500, Unit.Gram, SupermarketSection.MeatFishVegetarian) with { Note = "in cubes", Section = "For the sauce" })]);

        var text = ShoppingLineText.Export(result.Lines, "en", AmountIn(AppCultures.English()));

        Assert.Equal("3 bananas\n3 onions + 100 g\n500 g chicken breast", text);
    }

    [Fact]
    public void Export_AnEmptyList_IsEmptyText()
    {
        Assert.Equal("", ShoppingLineText.Export([], "en", AmountIn(AppCultures.English())));
    }
}
