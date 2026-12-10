using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class ContributedFitTests
{
    private static readonly BaseLineCopy Chicken = new(1, 600m, Unit.Gram);
    private static readonly BaseLineCopy Onion = new(2, 1m, Unit.Piece);
    private static readonly BaseLineCopy Lime = new(3, 1m, Unit.Piece);
    private static readonly BaseLineCopy Salt = new(4, 1m, Unit.Pinch);

    private static FitChange Replace(int from, BaseLineCopy was) => new(from, was);

    private static FitChange Add() => new(null, null);

    private static FitStep Replaces(int step, string was) => new(step, null, was);

    private static FitStep After(int step, string was) => new(null, step, was);

    private static FitStep BeforeFirst() => new(null, -1, null);

    [Fact]
    public void Check_LinesAtTheirPlace_FitAndStay()
    {
        var fit = ContributedFit.Check([Replace(0, Chicken), Replace(2, Lime), Add()], [], [Chicken, Onion, Lime], []);

        Assert.True(fit.Fits);
        Assert.Equal([0, 2, null], fit.FromLines);
    }

    [Fact]
    public void Check_ALineThatMoved_FollowsItWhenItIsTheOnlyOneWithThatCopy()
    {
        var fit = ContributedFit.Check([Replace(2, Lime)], [], [Lime, Chicken, Onion], []);

        Assert.True(fit.Fits);
        Assert.Equal([0], fit.FromLines);
    }

    [Fact]
    public void Check_ALineThatWasRemoved_NeedsAnUpdateAndKeepsItsPosition()
    {
        var fit = ContributedFit.Check([Replace(0, Chicken), Replace(1, Onion)], [], [Onion, Lime], []);

        Assert.False(fit.Fits);
        Assert.Equal([0], fit.BadChanges);
        Assert.Equal([0, 0], fit.FromLines);
    }

    [Theory]
    [InlineData(500)]
    [InlineData(700)]
    public void Check_ALineWithAnotherAmount_NeedsAnUpdate(int amount)
    {
        var fit = ContributedFit.Check([Replace(0, Chicken)], [], [Chicken with { Amount = amount }], []);

        Assert.False(fit.Fits);
        Assert.Equal([0], fit.BadChanges);
    }

    [Fact]
    public void Check_ALineWithAnotherUnitOrIngredient_NeedsAnUpdate()
    {
        Assert.False(ContributedFit.Check([Replace(0, Chicken)], [], [Chicken with { Unit = Unit.Kilogram }], []).Fits);
        Assert.False(ContributedFit.Check([Replace(0, Chicken)], [], [Chicken with { IngredientId = 9 }], []).Fits);
    }

    [Fact]
    public void Check_TwoEqualLinesAtOtherPositions_NeedsAnUpdate()
    {
        var fit = ContributedFit.Check([Replace(0, Salt)], [], [Chicken, Salt, Salt], []);

        Assert.False(fit.Fits);
    }

    [Fact]
    public void Check_TwoChangesThatLandOnTheSameLine_MarksTheSecond()
    {
        // Two equal lines became one: the change at 1 matches where it is, and the one at 2 can only go there too.
        var fit = ContributedFit.Check([Replace(1, Salt), Replace(2, Salt)], [], [Chicken, Salt], []);

        Assert.False(fit.Fits);
        Assert.Equal([1], fit.BadChanges);
        Assert.Equal([1, 2], fit.FromLines);
    }

    [Fact]
    public void Check_AChangeThatMatchesWhereItIs_KeepsItsLineAgainstAMovedOne()
    {
        // The first of two equal lines got another amount: the change at 1 matches where it is, and the one at 0 can only go there too.
        var fit = ContributedFit.Check([Replace(0, Salt), Replace(1, Salt)], [], [Onion, Salt], []);

        Assert.Equal([0], fit.BadChanges);
        Assert.Equal([0, 1], fit.FromLines);
    }

    [Fact]
    public void Check_TwoStepsThatReplaceTheSameStep_MarksTheSecond()
    {
        var fit = ContributedFit.Check([], [Replaces(1, "Fry."), Replaces(2, "Fry.")], [], ["Boil.", "Fry."]);

        Assert.False(fit.Fits);
        Assert.Equal([1], fit.BadSteps);
    }

    [Fact]
    public void Check_TwoStepsAfterTheSameStep_BothFit()
    {
        var fit = ContributedFit.Check([], [After(1, "Fry."), After(1, "Fry.")], [], ["Boil.", "Fry."]);

        Assert.True(fit.Fits);
    }

    [Fact]
    public void Check_TwoEqualLines_KeepsThePointerThatStillMatches()
    {
        var fit = ContributedFit.Check([Replace(2, Salt)], [], [Chicken, Salt, Salt], []);

        Assert.True(fit.Fits);
        Assert.Equal([2], fit.FromLines);
    }

    [Fact]
    public void Check_AStepAtItsPlace_Stays()
    {
        var fit = ContributedFit.Check([], [Replaces(0, "Cook the rice."), After(1, "Serve."), BeforeFirst()], [], ["Cook the rice.", "Serve."]);

        Assert.True(fit.Fits);
        Assert.Equal([0, null, null], fit.ReplacesSteps);
        Assert.Equal([null, 1, -1], fit.AfterSteps);
    }

    [Fact]
    public void Check_AStepThatMoved_FollowsItsText()
    {
        var fit = ContributedFit.Check([], [Replaces(0, "Cook the rice."), After(1, "Serve.")], [], ["Serve.", "Chop.", "Cook the rice."]);

        Assert.True(fit.Fits);
        Assert.Equal([2, null], fit.ReplacesSteps);
        Assert.Equal([null, 0], fit.AfterSteps);
    }

    [Fact]
    public void Check_AStepWithRewrittenOrRemovedText_NeedsAnUpdate()
    {
        var fit = ContributedFit.Check([], [Replaces(0, "Cook the rice."), After(1, "Serve.")], [], ["Boil the rice.", "Serve it."]);

        Assert.False(fit.Fits);
        Assert.Equal([0, 1], fit.BadSteps);
        Assert.Equal([0, null], fit.ReplacesSteps);
        Assert.Equal([null, 1], fit.AfterSteps);
    }

    [Fact]
    public void Check_TheTextOfAStepIsComparedWithoutOuterSpaces()
    {
        var fit = ContributedFit.Check([], [Replaces(0, " Serve.")], [], ["Serve. "]);

        Assert.True(fit.Fits);
    }

    [Fact]
    public void Check_BeforeTheFirstStep_AlwaysFits_AlsoWithNoSteps()
    {
        Assert.True(ContributedFit.Check([], [BeforeFirst()], [], []).Fits);
    }

    [Fact]
    public void Check_APointerOutOfRange_NeedsAnUpdate()
    {
        var fit = ContributedFit.Check([Replace(5, Lime)], [Replaces(4, "Serve.")], [Chicken], ["Cook."]);

        Assert.Equal([0], fit.BadChanges);
        Assert.Equal([0], fit.BadSteps);
    }
}
