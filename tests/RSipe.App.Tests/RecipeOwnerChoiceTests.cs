using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>Whose recipes the member picked for the start screen.</summary>
public sealed class RecipeOwnerChoiceTests
{
    private readonly FakeStorage _storage = new();

    [Fact]
    public void Value_NothingKept_IsAll()
    {
        Assert.Equal(RecipeOwner.All, new RecipeOwnerChoice(_storage).Value);
    }

    [Fact]
    public void Value_KeepsThePickAcrossARestart_AsTheNameOfThePick()
    {
        new RecipeOwnerChoice(_storage).Value = RecipeOwner.Others;

        Assert.Equal(RecipeOwner.Others, new RecipeOwnerChoice(_storage).Value);
        Assert.Equal("Others", _storage.Get("rsipe.owner"));
    }

    [Fact]
    public void Value_AKeptTextThatIsNotAPick_IsAll()
    {
        _storage.Set("rsipe.owner", "everyone");

        Assert.Equal(RecipeOwner.All, new RecipeOwnerChoice(_storage).Value);
    }

    [Fact]
    public void Value_ReadsStorageOnceAndNotAtConstruction()
    {
        var reads = 0;
        var storage = new FakeStorage { OnGet = _ => reads++ };

        var choice = new RecipeOwnerChoice(storage);
        Assert.Equal(0, reads);

        _ = choice.Value;
        _ = choice.Value;
        Assert.Equal(1, reads);
    }
}
