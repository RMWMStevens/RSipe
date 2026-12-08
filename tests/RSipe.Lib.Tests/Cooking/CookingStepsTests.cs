using RSipe.Lib.Cooking;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Cooking;

public sealed class CookingStepsTests
{
    private static RecipeStep Step(string text, bool prep) => new(text, null, prep);

    // The author's order mixes prep and cook steps.
    private static readonly RecipeStep[] Mixed = [Step("cook a", false), Step("prep a", true), Step("cook b", false), Step("prep b", true)];

    [Fact]
    public void Of_PrepFirst_NumbersThePrepStepsFirst_LikeTheRecipePage()
    {
        var steps = CookingSteps.Of(StepLayout.PrepFirst, Mixed);

        Assert.Equal(["prep a", "prep b", "cook a", "cook b"], steps.Steps.Select(step => step.Text));
        Assert.Equal("prep b", steps[2].Text);
        Assert.Equal("cook a", steps[3].Text);
        Assert.True(steps.Grouped);
        Assert.Equal(2, steps.PrepCount);
        Assert.Equal(4, steps.Count);
    }

    [Fact]
    public void GroupOf_PrepFirst_SplitsAtThePrepCount()
    {
        var steps = CookingSteps.Of(StepLayout.PrepFirst, Mixed);

        Assert.Equal([CookingGroup.Prep, CookingGroup.Prep, CookingGroup.Cook, CookingGroup.Cook], Enumerable.Range(1, 4).Select(steps.GroupOf));
    }

    [Fact]
    public void Of_OtherLayout_KeepsTheAuthorsOrderAndHasNoGroups()
    {
        var steps = CookingSteps.Of(StepLayout.OneList, Mixed);

        Assert.Equal(["cook a", "prep a", "cook b", "prep b"], steps.Steps.Select(step => step.Text));
        Assert.False(steps.Grouped);
        Assert.Equal(0, steps.PrepCount);
        Assert.Equal(CookingGroup.None, steps.GroupOf(2));
    }

    [Fact]
    public void Of_PrepFirstWithOnlyCookSteps_HasNoPrepSteps()
    {
        var steps = CookingSteps.Of(StepLayout.PrepFirst, [Step("a", false), Step("b", false)]);

        Assert.Equal(0, steps.PrepCount);
        Assert.Equal(CookingGroup.Cook, steps.GroupOf(1));
    }
}
