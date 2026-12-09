using RSipe.Lib.Cooking;

namespace RSipe.Lib.Tests.Cooking;

public sealed class CookingScreenTests
{
    [Fact]
    public void Next_WalksFromTheIngredientsThroughEveryStepToTheOverview()
    {
        var screens = new List<CookingScreen> { CookingScreen.Ingredients };
        while (screens[^1].Kind != CookingScreenKind.Overview)
            screens.Add(screens[^1].Next(3));

        Assert.Equal(
            [CookingScreen.Ingredients, CookingScreen.ForStep(1), CookingScreen.ForStep(2), CookingScreen.ForStep(3), CookingScreen.Overview(3)],
            screens);
    }

    [Fact]
    public void Previous_WalksBackToTheIngredients()
    {
        Assert.Equal(CookingScreen.ForStep(2), CookingScreen.ForStep(3).Previous());
        Assert.Equal(CookingScreen.Ingredients, CookingScreen.ForStep(1).Previous());
    }

    [Fact]
    public void Valid_AStepThatIsNotInTheRecipe_IsTheIngredients()
    {
        Assert.Equal(CookingScreen.ForStep(3), CookingScreen.ForStep(3).Valid(3));
        Assert.Equal(CookingScreen.Ingredients, CookingScreen.ForStep(4).Valid(3));
        Assert.Equal(CookingScreen.Ingredients, CookingScreen.ForStep(0).Valid(3));
        Assert.Equal(CookingScreen.Overview(), CookingScreen.Overview(4).Valid(3));
        Assert.Equal(CookingScreen.Overview(2), CookingScreen.Overview(2).Valid(3));
        Assert.Equal(CookingScreen.Ingredients, CookingScreen.Ingredients.Valid(0));
    }
}
