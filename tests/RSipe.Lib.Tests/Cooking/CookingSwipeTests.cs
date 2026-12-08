using RSipe.Lib.Cooking;

namespace RSipe.Lib.Tests.Cooking;

public sealed class CookingSwipeTests
{
    [Theory]
    [InlineData(-120, 0, CookingMove.Next)]
    [InlineData(120, 0, CookingMove.Previous)]
    [InlineData(-90, 30, CookingMove.Next)]
    [InlineData(90, -40, CookingMove.Previous)]
    [InlineData(-60, 0, CookingMove.Next)]
    public void Of_AMostlySidewaysMove_IsASwipe(double dx, double dy, CookingMove expected) =>
        Assert.Equal(expected, CookingSwipe.Of(dx, dy));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-59, 0)]
    [InlineData(40, 5)]
    [InlineData(-100, 80)]
    [InlineData(-100, -51)]
    [InlineData(5, 300)]
    public void Of_ATapAShortMoveOrAScroll_IsNotASwipe(double dx, double dy) =>
        Assert.Equal(CookingMove.None, CookingSwipe.Of(dx, dy));

    [Fact]
    public void Swipe_OnAStep_GoesLikeTheBackAndNextButtons()
    {
        Assert.Equal(CookingScreen.ForStep(4), CookingScreen.ForStep(3).Swipe(CookingMove.Next, 7));
        Assert.Equal(CookingScreen.ForStep(2), CookingScreen.ForStep(3).Swipe(CookingMove.Previous, 7));
        Assert.Equal(CookingScreen.Ingredients, CookingScreen.ForStep(1).Swipe(CookingMove.Previous, 7));
        Assert.Equal(CookingScreen.Overview(7), CookingScreen.ForStep(7).Swipe(CookingMove.Next, 7));
        Assert.Equal(CookingScreen.ForStep(3), CookingScreen.ForStep(3).Swipe(CookingMove.None, 7));
    }

    [Fact]
    public void Swipe_OnTheIngredients_GoesToStepOneAndNotBack()
    {
        Assert.Equal(CookingScreen.ForStep(1), CookingScreen.Ingredients.Swipe(CookingMove.Next, 7));
        Assert.Equal(CookingScreen.Ingredients, CookingScreen.Ingredients.Swipe(CookingMove.Previous, 7));
    }

    [Theory]
    [InlineData(CookingMove.Next)]
    [InlineData(CookingMove.Previous)]
    public void Swipe_OnTheOverview_StaysThere(CookingMove move) =>
        Assert.Equal(CookingScreen.Overview(4), CookingScreen.Overview(4).Swipe(move, 7));
}
