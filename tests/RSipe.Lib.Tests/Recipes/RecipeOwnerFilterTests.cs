using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class RecipeOwnerFilterTests
{
    // Recipe 1 and 3 are mine (3 is a draft), 2 and 4 are someone else's (4 is pinned).
    private static readonly RecipeSummary[] List =
    [
        new(1, "Soup", RecipeTypes.Dinner, null, "Mia", false, true),
        new(2, "Stew", RecipeTypes.Dinner, null, "Bas", false, false),
        new(3, "Draft", RecipeTypes.Lunch, null, "Mia", true, true),
        new(4, "Pie", RecipeTypes.Dinner, null, "Cleo", false, false, PinnedAt: new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc)),
    ];

    private static int[] Ids(IEnumerable<RecipeSummary> recipes) => [.. recipes.Select(recipe => recipe.Id)];

    [Fact]
    public void All_KeepsEveryRecipe()
    {
        Assert.Equal([1, 2, 3, 4], Ids(RecipeOwnerFilter.Apply(List, RecipeOwner.All)));
    }

    [Fact]
    public void Mine_KeepsTheMembersOwnRecipes_DraftsToo()
    {
        Assert.Equal([1, 3], Ids(RecipeOwnerFilter.Apply(List, RecipeOwner.Mine)));
    }

    [Fact]
    public void Others_KeepsTheRest_PinnedOnesToo()
    {
        Assert.Equal([2, 4], Ids(RecipeOwnerFilter.Apply(List, RecipeOwner.Others)));
    }

    [Fact]
    public void Apply_KeepsTheOrderOfTheList()
    {
        RecipeSummary[] reversed = [.. List.Reverse()];

        Assert.Equal([4, 2], Ids(RecipeOwnerFilter.Apply(reversed, RecipeOwner.Others)));
    }

    [Fact]
    public void Apply_AnEmptyListStaysEmpty()
    {
        Assert.Empty(RecipeOwnerFilter.Apply([], RecipeOwner.Mine));
    }

    [Theory]
    [InlineData(RecipeOwner.All)]
    [InlineData(RecipeOwner.Mine)]
    [InlineData(RecipeOwner.Others)]
    public void Key_ThenParse_GivesTheSamePick(RecipeOwner owner)
    {
        Assert.Equal(owner, RecipeOwnerFilter.Parse(RecipeOwnerFilter.Key(owner), RecipeOwner.Others == owner ? RecipeOwner.All : RecipeOwner.Others));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("mine")]
    [InlineData("7")]
    [InlineData("Everyone")]
    public void Parse_ATextThatIsNotAPick_GivesTheFallback(string? text)
    {
        Assert.Equal(RecipeOwner.All, RecipeOwnerFilter.Parse(text));
        Assert.Equal(RecipeOwner.Mine, RecipeOwnerFilter.Parse(text, RecipeOwner.Mine));
    }
}
