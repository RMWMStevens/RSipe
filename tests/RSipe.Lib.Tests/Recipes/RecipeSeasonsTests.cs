using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class RecipeSeasonsTests
{
    [Fact]
    public void All_IsEverySeasonOnce_SeasonsFirstAndThenTheSpecialDays()
    {
        Assert.Equal(
            ["Spring", "Summer", "Autumn", "Winter", "Easter", "Sinterklaas", "Christmas", "NewYearsEve"],
            RecipeSeasonOrder.All.Select(season => season.ToString()));
        Assert.Equal(Enum.GetValues<RecipeSeasons>().Where(season => season != RecipeSeasons.None), RecipeSeasonOrder.All);
    }

    [Fact]
    public void Seasons_ChristmasAndSummer_GivesTheirKeysInScreenOrder()
    {
        Assert.Equal("SeasonSummer, SeasonChristmas", RecipeWords.Seasons(key => key, RecipeSeasons.Christmas | RecipeSeasons.Summer));
    }
}
