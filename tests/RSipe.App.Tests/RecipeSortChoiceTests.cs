using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The order picked for the start screen.</summary>
public sealed class RecipeSortChoiceTests
{
    private readonly FakeStorage _storage = new();

    [Fact]
    public void Value_NothingKept_IsNewest()
    {
        Assert.Equal(RecipeSortBy.Newest, new RecipeSortChoice(_storage).Value);
    }

    [Fact]
    public void Value_FindNothingKept_IsPopular_AndItsPickIsApartFromTheStartScreens()
    {
        Assert.Equal(RecipeSortBy.Popular, new FindSortChoice(_storage).Value);

        new FindSortChoice(_storage).Value = RecipeSortBy.NameAscending;

        Assert.Equal(RecipeSortBy.NameAscending, new FindSortChoice(_storage).Value);
        Assert.Equal(RecipeSortBy.Newest, new RecipeSortChoice(_storage).Value);
    }

    [Fact]
    public void Value_KeepsThePickAcrossARestart()
    {
        new RecipeSortChoice(_storage).Value = RecipeSortBy.TimeDescending;

        Assert.Equal(RecipeSortBy.TimeDescending, new RecipeSortChoice(_storage).Value);
    }

    [Fact]
    public void Value_ReadsStorageOnceAndNotAtConstruction()
    {
        var reads = 0;
        var storage = new FakeStorage { OnGet = _ => reads++ };

        var choice = new RecipeSortChoice(storage);
        Assert.Equal(0, reads);

        _ = choice.Value;
        _ = choice.Value;
        Assert.Equal(1, reads);
    }
}
