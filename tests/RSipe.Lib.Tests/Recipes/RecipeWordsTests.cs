using System.Globalization;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class RecipeWordsTests
{
    // Each word is its own key, so a test sees which key was asked for.
    private static string Key(string key) => key;

    private static readonly CultureInfo English = new("en");

    [Fact]
    public void Types_TwoTypes_ListsMostCommonFirst()
    {
        Assert.Equal("TypeDinner, TypeBreakfast", RecipeWords.Types(Key, RecipeTypes.Breakfast | RecipeTypes.Dinner));
    }

    [Theory]
    [InlineData(1, YieldUnit.People, "1 YieldPeopleOne")]
    [InlineData(4, YieldUnit.People, "4 YieldPeople")]
    [InlineData(24, YieldUnit.Pieces, "24 YieldPieces")]
    public void Yield_EachAmount_UsesTheSingularKeyOnlyForOne(int amount, YieldUnit unit, string expected)
    {
        Assert.Equal(expected, RecipeWords.Yield(Key, English, amount, unit));
    }

    [Theory]
    [InlineData(2, Unit.Tablespoon, "2 UnitTablespoon")]
    [InlineData(1, Unit.Pinch, "1 UnitPinch")]
    [InlineData(2, Unit.Pinch, "2 UnitPinches")]
    [InlineData(3, Unit.Piece, "3")]
    [InlineData(3, Unit.None, "3")]
    public void Amount_EachUnit_AddsItsWordOrNoneForPiecesAndNoUnit(int amount, Unit unit, string expected)
    {
        Assert.Equal(expected, RecipeWords.Amount(Key, English, amount, unit));
    }

    [Fact]
    public void Amount_NoAmount_IsEmpty()
    {
        Assert.Equal("", RecipeWords.Amount(Key, English, null, Unit.Gram));
    }

    [Fact]
    public void UnitAfter_PinchWithoutAnAmount_UsesTheSingular()
    {
        Assert.Equal("UnitPinch", RecipeWords.UnitAfter(Key, Unit.Pinch, null));
    }
}
