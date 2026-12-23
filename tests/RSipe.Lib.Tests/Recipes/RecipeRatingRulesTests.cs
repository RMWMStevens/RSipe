using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class RecipeRatingRulesTests
{
    [Theory]
    [InlineData(13, 3, 4.3)]
    [InlineData(9, 2, 4.5)]
    [InlineData(9, 3, 3.0)]
    public void Average_RoundsToOneDecimal(int sum, int count, double expected) =>
        Assert.Equal(expected, RecipeRatingRules.Average(sum, count));

    [Fact]
    public void Average_NoValues_IsNull() =>
        Assert.Null(RecipeRatingRules.Average(0, 0));

    [Fact]
    public void Average_OfARow_LeavesOutTheEmptyOnes()
    {
        Assert.Equal(4.5, RecipeRatingRules.Average([5, null, 4]));
        Assert.Null(RecipeRatingRules.Average([null, null]));
    }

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

    [Theory]
    [InlineData(0, null, RecipeRatingRules.TimeRightField)]
    [InlineData(6, null, RecipeRatingRules.TimeRightField)]
    [InlineData(null, 0, RecipeRatingRules.EaseField)]
    [InlineData(null, 6, RecipeRatingRules.EaseField)]
    public void Check_TimeRightAndEaseOutsideOneToFive_NameTheRow(int? timeRight, int? ease, string field)
    {
        var error = Assert.Single(RecipeRatingRules.Check(new RecipeRatingSave(4, TimeRight: timeRight, Ease: ease)));

        Assert.Equal((field, RecipeRule.OutOfRange), (error.Field, error.Rule));
    }

    [Fact]
    public void Check_EmptyOptionalRows_Pass() =>
        Assert.Empty(RecipeRatingRules.Check(new RecipeRatingSave(3)));
}
