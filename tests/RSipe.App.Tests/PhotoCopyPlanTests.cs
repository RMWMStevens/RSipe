using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>Which photos the device keeps and which it deletes, from synthetic lists and copies.</summary>
public sealed class PhotoCopyPlanTests
{
    private static RecipeSummary Summary(int id, string? photo = null) =>
        new(id, $"Recipe {id}", RecipeTypes.Dinner, null, "Cook", false, true, PhotoName: photo);

    private static string Path(int id, string name, bool small = false) => $"/api/v1/recipes/{id}/photos/{name}{(small ? "/small" : "")}";

    private static readonly IReadOnlySet<string> None = new HashSet<string>();

    [Fact]
    public void Of_RecipeWithDishAndBoxPhoto_WantsSmallAndLargeOfBoth()
    {
        var list = new[] { Summary(1, photo: "box") };
        var copies = new Dictionary<int, RecipeCopyInfo> { [1] = new(1, false, "dish", "box") };

        var plan = PhotoCopyPlan.Of(list, copies, None);

        // The small files first: the cards show those.
        Assert.Equal([Path(1, "box", true), Path(1, "dish", true), Path(1, "box"), Path(1, "dish")], plan.Fetch);
        Assert.Empty(plan.Delete);
    }

    [Fact]
    public void Of_ListedCardPhotoWithoutACopy_WantsThatPhotoOnly()
    {
        var plan = PhotoCopyPlan.Of([Summary(1, photo: "dish")], new Dictionary<int, RecipeCopyInfo>(), None);

        Assert.Equal([Path(1, "dish", true), Path(1, "dish")], plan.Fetch);
    }

    [Fact]
    public void Of_RecipeWithoutPhotos_WantsNothing()
    {
        var plan = PhotoCopyPlan.Of([Summary(1)], new Dictionary<int, RecipeCopyInfo> { [1] = new(1, false) }, None);

        Assert.Empty(plan.Fetch);
        Assert.Empty(plan.Delete);
    }

    [Fact]
    public void Of_PhotosAlreadyKept_AreNotFetchedAgain()
    {
        var list = new[] { Summary(1, photo: "dish") };
        var copies = new Dictionary<int, RecipeCopyInfo> { [1] = new(1, false, "dish", null) };
        var kept = new HashSet<string> { Path(1, "dish", true) };

        var plan = PhotoCopyPlan.Of(list, copies, kept);

        Assert.Equal([Path(1, "dish")], plan.Fetch);
        Assert.Empty(plan.Delete);
    }

    [Fact]
    public void Of_PhotoChangedAndRecipeLeft_DeletesTheOldFilesOnly()
    {
        // Recipe 1 has a new photo; recipe 2 left the start screen; recipe 3 is unchanged.
        var list = new[] { Summary(1, photo: "new"), Summary(3, photo: "same") };
        var copies = new Dictionary<int, RecipeCopyInfo> { [1] = new(2, false, "new", null), [3] = new(1, false, "same", null) };
        var kept = new HashSet<string>
        {
            Path(1, "old", true), Path(1, "old"), Path(2, "gone", true), Path(2, "gone"), Path(3, "same", true), Path(3, "same"),
        };

        var plan = PhotoCopyPlan.Of(list, copies, kept);

        Assert.Equal([Path(1, "new", true), Path(1, "new")], plan.Fetch);
        Assert.Equal([Path(1, "old"), Path(1, "old", true), Path(2, "gone"), Path(2, "gone", true)], plan.Delete);
    }

    [Fact]
    public void Of_CardPhotoOfTheListIsNotTheCopys_AlsoKeepsTheCopysPhotosUntilTheCopyIsNew()
    {
        // The photo changed on another device: the list names the new card photo, the copy still the old one.
        var plan = PhotoCopyPlan.Of([Summary(1, photo: "new")], new Dictionary<int, RecipeCopyInfo> { [1] = new(1, false, "old", null) }, None);

        Assert.Equal([Path(1, "new", true), Path(1, "old", true), Path(1, "new"), Path(1, "old")], plan.Fetch);
    }
}
