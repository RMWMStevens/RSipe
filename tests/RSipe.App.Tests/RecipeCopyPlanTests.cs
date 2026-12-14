using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>What the sync of the offline copies fetches and deletes, from the fresh list and the kept copies.</summary>
public sealed class RecipeCopyPlanTests
{
    private static RecipeSummary Summary(int id, int version = 1, string? translatedName = null) =>
        new(id, "Soup", RecipeTypes.Dinner, null, "Cook", false, true, Version: version, TranslatedName: translatedName);

    [Fact]
    public void Of_NewChangedUnchangedAndLeft_FetchesTheFirstTwoAndDeletesTheLast()
    {
        var kept = new Dictionary<int, RecipeCopyInfo>
        {
            [2] = new(1, false),
            [3] = new(4, false),
            [9] = new(1, false),
        };

        var plan = RecipeCopyPlan.Of([Summary(1), Summary(2, version: 2), Summary(3, version: 4)], kept);

        Assert.Equal([1, 2], plan.Fetch);
        Assert.Equal([9], plan.Delete);
    }

    [Fact]
    public void Of_CopyNewerThanTheList_Stays()
    {
        var plan = RecipeCopyPlan.Of([Summary(1, version: 2)], new Dictionary<int, RecipeCopyInfo> { [1] = new(3, false) });

        Assert.Empty(plan.Fetch);
        Assert.Empty(plan.Delete);
    }

    [Theory]
    [InlineData("Soep", false, true)]
    [InlineData("Soep", true, false)]
    [InlineData(null, false, false)]
    public void Of_TranslatedNameInTheList_FetchesACopyWithNoTranslation(string? translatedName, bool copyTranslated, bool fetched)
    {
        var plan = RecipeCopyPlan.Of([Summary(1, translatedName: translatedName)], new Dictionary<int, RecipeCopyInfo> { [1] = new(1, copyTranslated) });

        Assert.Equal(fetched, plan.Fetch.Contains(1));
    }

    [Theory]
    [InlineData("new", "old", null, true)]
    [InlineData("new", null, null, true)]
    [InlineData(null, "old", null, true)]
    [InlineData("box", "dish", "box", false)]
    [InlineData("dish", "dish", null, false)]
    [InlineData(null, null, null, false)]
    public void Of_CardPhotoOfTheListIsNotTheCopys_FetchesTheCopyAgain(string? listed, string? dish, string? box, bool fetched)
    {
        var summary = Summary(1) with { PhotoName = listed };
        var plan = RecipeCopyPlan.Of([summary], new Dictionary<int, RecipeCopyInfo> { [1] = new(1, false, dish, box) });

        Assert.Equal(fetched, plan.Fetch.Contains(1));
    }
}
