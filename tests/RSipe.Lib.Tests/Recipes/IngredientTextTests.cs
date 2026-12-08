using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class IngredientTextTests
{
    private static readonly IngredientName Onion = new(1, "ui", "uien", "onion", "onions");
    private static readonly IngredientName DutchOnly = new(2, "andijvie", null, null, null);

    [Theory]
    [InlineData(1, Unit.Piece, "nl", "ui")]
    [InlineData(1.5, Unit.Piece, "nl", "uien")]
    [InlineData(2, Unit.Piece, "en", "onions")]
    [InlineData(1, Unit.Piece, "en", "onion")]
    [InlineData(2, Unit.None, "en", "onions")]
    [InlineData(200, Unit.Gram, "en", "onions")]
    [InlineData(1, Unit.Kilogram, "nl", "uien")]
    [InlineData(2, Unit.Tablespoon, "en", "onion")]
    [InlineData(1, Unit.Pinch, "nl", "ui")]
    public void Name_PicksLanguageAndPlural(double amount, Unit unit, string language, string expected)
    {
        Assert.Equal(expected, IngredientText.Name(Onion, (decimal)amount, unit, language));
    }

    [Fact]
    public void Name_NoAmount_IsSingular()
    {
        Assert.Equal("onion", IngredientText.Name(Onion, null, Unit.None, "en"));
    }

    [Fact]
    public void Name_MissingInLanguage_UsesTheOther()
    {
        Assert.Equal("andijvie", IngredientText.Name(DutchOnly, 2m, Unit.Piece, "en"));
    }
}
