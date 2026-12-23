using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class RecipeRatingRulesTests
{
    [Theory]
    [InlineData(new[] { 5, 4, 4 }, 4.3)]
    [InlineData(new[] { 5, 4 }, 4.5)]
    [InlineData(new[] { 3, 3, 3 }, 3.0)]
    public void Average_RoundsToOneDecimal(int[] values, double expected) =>
        Assert.Equal(expected, RecipeRatingRules.Average(values));

    [Fact]
    public void Average_NoValues_IsNull() =>
        Assert.Null(RecipeRatingRules.Average([]));

    [Fact]
    public void Average_AHalfRoundsUp() =>
        Assert.Equal(3.3, RecipeRatingRules.Average(13, 4)); // 3.25 rounds to 3.3, not to 3.2.

    [Fact]
    public void Check_WithoutWouldMakeAgain_NamesTheRow()
    {
        var error = Assert.Single(RecipeRatingRules.Check(new RecipeRatingSave(null)));

        Assert.Equal((RecipeRatingRules.WouldMakeAgainField, RecipeRule.Required), (error.Field, error.Rule));
    }

    [Theory]
    [InlineData(0, null, RecipeRatingRules.WouldMakeAgainField)]
    [InlineData(6, null, RecipeRatingRules.WouldMakeAgainField)]
    [InlineData(4, 0, RecipeRatingRules.TasteField)]
    [InlineData(4, 6, RecipeRatingRules.TasteField)]
    public void Check_StarsOutsideOneToFive_NamesTheRow(int wouldMakeAgain, int? taste, string field)
    {
        var error = Assert.Single(RecipeRatingRules.Check(new RecipeRatingSave(wouldMakeAgain, taste)));

        Assert.Equal((field, RecipeRule.OutOfRange), (error.Field, error.Rule));
    }

    [Fact]
    public void Check_WithBothVariations_NamesTheContributedOne()
    {
        var error = Assert.Single(RecipeRatingRules.Check(new RecipeRatingSave(4, ContributedVariationId: 1, AuthorVariationName: "Extra")));

        Assert.Equal((RecipeRatingRules.ContributedVariationField, RecipeRule.UnknownValue), (error.Field, error.Rule));
    }

    [Fact]
    public void Check_AnAuthorVariationNameTooLong_NamesTheRow()
    {
        var error = Assert.Single(RecipeRatingRules.Check(new RecipeRatingSave(4, AuthorVariationName: new string('a', RecipeRules.VariationNameMax + 1))));

        Assert.Equal((RecipeRatingRules.AuthorVariationField, RecipeRule.TooLong), (error.Field, error.Rule));
    }

    [Fact]
    public void Check_EmptyOptionalRows_Pass() =>
        Assert.Empty(RecipeRatingRules.Check(new RecipeRatingSave(3)));
}
