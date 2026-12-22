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
    [InlineData(2, 1, true)]
    [InlineData(1, 1, false)]
    [InlineData(1, 3, false)]
    [InlineData(0, 0, false)]
    public void Of_ContentStampOfTheListIsHigherThanTheCopys_FetchesTheCopyAgain(int listed, int copyStamp, bool fetched)
    {
        // A photo or contributed variation change raises the stamp and leaves the version alone. A copy with a higher stamp
        // was just made on this device, after the list was read: it stays.
        var summary = Summary(1) with { ContentStamp = listed };
        var plan = RecipeCopyPlan.Of([summary], new Dictionary<int, RecipeCopyInfo> { [1] = new(1, false, ContentStamp: copyStamp) });

        Assert.Equal(fetched, plan.Fetch.Contains(1));
    }

    [Theory]
    [InlineData(20, 0, true)]
    [InlineData(0, 20, true)]
    [InlineData(20, 10, true)]
    [InlineData(10, 20, true)]
    [InlineData(20, 20, false)]
    public void Of_NotesStampOfTheListIsNotTheCopys_FetchesTheCopyAgain(long listed, long copyStamp, bool fetched)
    {
        // A note that was added, saved, hidden or deleted: the stamp goes up or down.
        var summary = Summary(1) with { NotesStamp = listed };
        var plan = RecipeCopyPlan.Of([summary], new Dictionary<int, RecipeCopyInfo> { [1] = new(1, false, NotesStamp: copyStamp) });

        Assert.Equal(fetched, plan.Fetch.Contains(1));
    }
}
