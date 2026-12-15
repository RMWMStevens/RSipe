using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The recipes a session keeps in memory (docs/features/loading.md).</summary>
public sealed class RecipeMemoryTests
{
    private readonly RecipeMemory _memory = new();

    private void Keep(int id, string name = "Soup") => _memory.Put(RecipeCopyStoreTests.Details(id, name: name), _memory.Generation);

    [Fact]
    public void Put_ThenGet_GivesTheRecipe_AndAnotherIdGivesNothing()
    {
        Keep(1);

        Assert.Equal("Soup", _memory.Get(1)!.Name);
        Assert.Null(_memory.Get(2));
    }

    [Fact]
    public void Put_SameRecipeAgain_ReplacesIt()
    {
        Keep(1);
        Keep(1, "Stew");

        Assert.Equal("Stew", _memory.Get(1)!.Name);
    }

    [Fact]
    public void Put_PastTheCapacity_ForgetsTheOneUsedLongestAgo()
    {
        for (var id = 1; id <= RecipeMemory.Capacity; id++)
        {
            Keep(id);
        }
        // Using recipe 1 makes recipe 2 the oldest.
        _memory.Get(1);

        Keep(100);

        Assert.NotNull(_memory.Get(1));
        Assert.Null(_memory.Get(2));
        Assert.NotNull(_memory.Get(100));
    }

    [Fact]
    public void Drop_ForgetsThatRecipeOnly()
    {
        Keep(1);
        Keep(2);

        _memory.Drop(1);

        Assert.Null(_memory.Get(1));
        Assert.NotNull(_memory.Get(2));
    }

    [Fact]
    public void Put_AnswerOfACallThatStartedBeforeADrop_IsIgnored()
    {
        var started = _memory.Generation;
        _memory.Drop(1);

        _memory.Put(RecipeCopyStoreTests.Details(1, name: "Old"), started);

        Assert.Null(_memory.Get(1));
    }

    [Fact]
    public void Clear_ForgetsEveryRecipe_AndIgnoresAnswersOfCallsThatStartedBefore()
    {
        Keep(1);
        var started = _memory.Generation;

        _memory.Clear();
        _memory.Put(RecipeCopyStoreTests.Details(2), started);

        Assert.Null(_memory.Get(1));
        Assert.Null(_memory.Get(2));
    }
}
