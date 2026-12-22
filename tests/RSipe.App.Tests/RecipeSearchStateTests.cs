using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

public sealed class RecipeSearchStateTests
{
    private static readonly RecipeSummary Soup = new(1, "Soup", RecipeTypes.Dinner, 30, "Me", false, true);

    [Theory]
    [InlineData(false, true, true, 2, "…")]
    [InlineData(false, false, false, 2, "…")]
    [InlineData(false, false, true, 2, "2")]
    [InlineData(false, false, true, 0, "0")]
    [InlineData(true, false, false, 2, "2")]
    [InlineData(true, false, false, 0, null)]
    public void TitleCount_FollowsTheSearch(bool failed, bool waiting, bool answered, int cards, string? expected)
    {
        var search = new RecipeSearchState { Failed = failed, Waiting = waiting, Results = answered ? [Soup] : null };

        Assert.Equal(expected, search.TitleCount(cards));
    }
}
