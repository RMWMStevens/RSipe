using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class ReadyStepsTests
{
    [Fact]
    public void All_GrowsFromFiveMinutesToSevenDays()
    {
        var steps = ReadySteps.All;

        Assert.Equal(5, steps[0]);
        Assert.Equal(RecipeRules.ReadyInMax, steps[^1]);
        Assert.Equal(steps.Distinct().Count(), steps.Count);
        Assert.Equal(steps.Order(), steps);
        // Every step is a whole number of the unit of its part of the ladder.
        Assert.All(steps.Where(step => step <= 60), step => Assert.Equal(0, step % 5));
        Assert.All(steps.Where(step => step is > 60 and <= 120), step => Assert.Equal(0, step % 15));
        Assert.All(steps.Where(step => step is > 120 and <= 240), step => Assert.Equal(0, step % 30));
        Assert.All(steps.Where(step => step is > 240 and <= 1440), step => Assert.Equal(0, step % 60));
        Assert.All(steps.Where(step => step > 1440), step => Assert.Equal(0, step % 1440));
    }

    [Theory]
    [InlineData(60, 75)]
    [InlineData(120, 150)]
    [InlineData(240, 300)]
    [InlineData(1440, 2880)]
    [InlineData(5760, 7200)]
    public void All_ChangesTheStepSizeAfterTheLimit(int limit, int next)
    {
        var steps = ReadySteps.All;

        Assert.Contains(limit, steps);
        Assert.Equal(next, steps[steps.ToList().IndexOf(limit) + 1]);
    }

    [Theory]
    [InlineData(10, 45, 10, 45)]
    [InlineData(12, 47, 10, 50)]
    [InlineData(7, 52, 5, 55)]
    [InlineData(58, 62, 55, 75)]
    [InlineData(100, 140, 90, 150)]
    [InlineData(1500, 2000, 1440, 2880)]
    [InlineData(1, 3, 5, 10)]
    [InlineData(10, 10, 10, 15)]
    [InlineData(10080, 10080, 8640, 10080)]
    [InlineData(5, 10080, 5, 10080)]
    public void Between_RoundsTheEndsOutToSteps(int shortest, int longest, int expectedFirst, int expectedLast)
    {
        var steps = ReadySteps.Between(shortest, longest);

        Assert.Equal(expectedFirst, steps[0]);
        Assert.Equal(expectedLast, steps[^1]);
        Assert.All(steps, step => Assert.Contains(step, ReadySteps.All));
    }

    [Fact]
    public void Between_AboveTheLastStep_EndsAtTheLastStep()
    {
        Assert.Equal(RecipeRules.ReadyInMax, ReadySteps.Between(9000, 20000)[^1]);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 5)]
    [InlineData(60, 60)]
    [InlineData(300, 300)]
    [InlineData(10080, 10080)]
    [InlineData(20000, 20000)]
    public void Between_SameTimes_HasAtLeastTwoSteps(int shortest, int longest)
    {
        Assert.True(ReadySteps.Between(shortest, longest).Count >= 2);
    }

    [Theory]
    [InlineData(10, 0)]
    [InlineData(20, 2)]
    [InlineData(22, 2)]
    [InlineData(23, 3)]
    [InlineData(500, 3)]
    public void NearestIndex_IsTheClosestStep(int minutes, int expected)
    {
        var steps = ReadySteps.Between(10, 25);

        Assert.Equal(new[] { 10, 15, 20, 25 }, steps);
        Assert.Equal(expected, ReadySteps.NearestIndex(steps, minutes));
    }

    [Fact]
    public void ForList_OneTimeAndNoLimit_HasNothingToSlideBetween()
    {
        Assert.Null(ReadySteps.ForList([30, 30], null, null));
        Assert.Null(ReadySteps.ForList([], null, null));
    }

    [Fact]
    public void ForList_TwoTimes_RoundsTheEndsOutToSteps()
    {
        Assert.Equal(new[] { 10, 15, 20, 25, 30, 35, 40, 45, 50 }, ReadySteps.ForList([12, 48], null, null));
    }

    [Fact]
    public void ForList_OneTimeAndALimit_StillGivesSteps()
    {
        var steps = ReadySteps.ForList([30], 30, null);

        Assert.NotNull(steps);
        Assert.Equal(new[] { 25, 30 }, steps);
    }

    [Fact]
    public void ForList_ALimitOutsideTheData_StaysInsideTheEnds()
    {
        var steps = ReadySteps.ForList([30, 45], 20, 120)!;

        Assert.Equal(15, steps[0]);
        Assert.Equal(150, steps[^1]);
        Assert.Equal(1, ReadySteps.NearestIndex(steps, 20));
        Assert.Equal(steps.Count - 2, ReadySteps.NearestIndex(steps, 120));
    }
}
