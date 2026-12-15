using RSipe.Lib.Cooking;

namespace RSipe.Lib.Tests.Cooking;

public sealed class CookingScreenTests
{
    [Fact]
    public void Next_WalksFromTheIngredientsThroughEveryStepToTheOverview()
    {
        var screens = new List<CookingScreen> { CookingScreen.Ingredients };
        while (screens[^1].Kind != CookingScreenKind.Overview)
        {
            screens.Add(screens[^1].Next(3));
        }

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
    public void LeaveOverview_FromAStep_IsThatStep() =>
        Assert.Equal(CookingScreen.ForStep(3), CookingScreen.Overview(3).LeaveOverview());

    [Fact]
    public void LeaveOverview_WithNoStep_IsTheIngredients() =>
        Assert.Equal(CookingScreen.Ingredients, CookingScreen.Overview().LeaveOverview());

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

    [Fact]
    public void IsAfter_OrdersTheIngredientsThenTheStepsThenTheOverview()
    {
        Assert.True(CookingScreen.ForStep(1).IsAfter(CookingScreen.Ingredients));
        Assert.True(CookingScreen.ForStep(3).IsAfter(CookingScreen.ForStep(2)));
        Assert.True(CookingScreen.Overview(2).IsAfter(CookingScreen.ForStep(9)));
        Assert.False(CookingScreen.Ingredients.IsAfter(CookingScreen.ForStep(1)));
        Assert.False(CookingScreen.ForStep(2).IsAfter(CookingScreen.ForStep(3)));
        Assert.False(CookingScreen.ForStep(4).IsAfter(CookingScreen.Overview(4)));
        Assert.False(CookingScreen.Overview(1).IsAfter(CookingScreen.Overview(5)));
        Assert.False(CookingScreen.ForStep(2).IsAfter(CookingScreen.ForStep(2)));
    }
}
