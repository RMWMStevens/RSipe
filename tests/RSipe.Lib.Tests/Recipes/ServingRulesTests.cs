using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class ServingRulesTests
{
    [Theory]
    [InlineData(YieldUnit.Pieces, true)]
    [InlineData(YieldUnit.People, false)]
    [InlineData(YieldUnit.Tins, false)]
    public void InBatches_OnlyForPieces(YieldUnit unit, bool expected) => Assert.Equal(expected, ServingRules.InBatches(unit));

    [Theory]
    [InlineData(25, 40)]
    [InlineData(24, 41)]
    [InlineData(400, 2)]
    [InlineData(500, 2)]
    [InlineData(501, 1)]
    [InlineData(1000, 1)]
    [InlineData(1, 1000)]
    public void MaxBatches_KeepsThePiecesWithinTheYieldLimit(int recipeYield, int expected) =>
        Assert.Equal(expected, ServingRules.MaxBatches(recipeYield));

    // The batch values of a recipe, walked up from half a batch.
    private static List<decimal> Up(int recipeYield)
    {
        var values = new List<decimal> { ServingRules.Fit(YieldUnit.Pieces, recipeYield, 0) };
        while (ServingRules.CanStep(YieldUnit.Pieces, recipeYield, values[^1], 1))
        {
            values.Add(ServingRules.Step(YieldUnit.Pieces, recipeYield, values[^1], 1));
        }
        return values;
    }

    [Fact]
    public void Step_Yield25_GoesHalfOneTwoThreeUpToFortyBatches()
    {
        var values = Up(25);

        Assert.Equal(12.5m, values[0]);
        Assert.Equal(25m, values[1]);
        Assert.Equal(50m, values[2]);
        Assert.Equal(75m, values[3]);
        Assert.Equal(41, values.Count);
        Assert.Equal(1000m, values[^1]);
    }

    [Fact]
    public void Step_Yield24_StopsAtFortyOneBatches() => Assert.Equal(984m, Up(24)[^1]);

    [Fact]
    public void Step_Yield400_HasHalfOneAndTwo() => Assert.Equal([200m, 400m, 800m], Up(400));

    [Fact]
    public void Step_Yield1000_HasHalfAndOne() => Assert.Equal([500m, 1000m], Up(1000));

    [Fact]
    public void Step_Yield1_HasHalfThenWholePieces()
    {
        var values = Up(1);

        Assert.Equal([0.5m, 1m, 2m], values.Take(3));
        Assert.Equal(1000, values.Count - 1);
    }

    [Fact]
    public void Step_Down_WalksBackToHalfAndStops()
    {
        Assert.Equal(25m, ServingRules.Step(YieldUnit.Pieces, 25, 50, -1));
        Assert.Equal(12.5m, ServingRules.Step(YieldUnit.Pieces, 25, 25, -1));
        Assert.Equal(12.5m, ServingRules.Step(YieldUnit.Pieces, 25, 12.5m, -1));
        Assert.False(ServingRules.CanStep(YieldUnit.Pieces, 25, 12.5m, -1));
        Assert.False(ServingRules.CanStep(YieldUnit.Pieces, 25, 1000, 1));
        Assert.True(ServingRules.CanStep(YieldUnit.Pieces, 25, 25, -1));
    }

    [Fact]
    public void Step_PeopleAndTins_GoByOneAndStopAtTheLimits()
    {
        Assert.Equal(5m, ServingRules.Step(YieldUnit.People, 4, 4, 1));
        Assert.Equal(3m, ServingRules.Step(YieldUnit.Tins, 4, 4, -1));
        Assert.False(ServingRules.CanStep(YieldUnit.People, 4, 1, -1));
        Assert.False(ServingRules.CanStep(YieldUnit.People, 4, 1000, 1));
    }

    [Theory]
    [InlineData(0.1, 0.5)]
    [InlineData(0.5, 0.5)]
    [InlineData(0.74, 0.5)]
    [InlineData(0.75, 1)]
    [InlineData(1, 1)]
    [InlineData(1.49, 1)]
    [InlineData(1.5, 2)]
    [InlineData(2.4, 2)]
    [InlineData(99, 40)]
    [InlineData(-3, 0.5)]
    public void Fit_BatchRecipeOf25_GoesToTheNearestBatchValue(double batches, double expected) =>
        Assert.Equal((decimal)expected * 25, ServingRules.Fit(YieldUnit.Pieces, 25, (decimal)batches * 25));

    [Theory]
    [InlineData(26, 25)]
    [InlineData(27, 25)]
    [InlineData(38, 50)]
    [InlineData(12, 12.5)]
    [InlineData(0, 12.5)]
    public void Fit_ValueKeptBeforeBatches_GoesToTheNearestBatchValue(double kept, double expected) =>
        Assert.Equal((decimal)expected, ServingRules.Fit(YieldUnit.Pieces, 25, (decimal)kept));

    [Theory]
    [InlineData(YieldUnit.People, 6.4, 6)]
    [InlineData(YieldUnit.People, 6.5, 7)]
    [InlineData(YieldUnit.Tins, 0, 1)]
    [InlineData(YieldUnit.Tins, 5000, 1000)]
    public void Fit_OtherRecipes_GoToAWholeNumberWithinTheLimits(YieldUnit unit, double servings, double expected) =>
        Assert.Equal((decimal)expected, ServingRules.Fit(unit, 4, (decimal)servings));

    [Theory]
    [InlineData("½", 12.5)]
    [InlineData("0,5", 12.5)]
    [InlineData("0.5", 12.5)]
    [InlineData("1", 25)]
    [InlineData("1.5", 50)]
    [InlineData("1½", 50)]
    [InlineData("0.6", 12.5)]
    [InlineData("2", 50)]
    [InlineData("99", 1000)]
    public void TryParseBatches_AcceptsHalvesAndNumbers(string text, double expected)
    {
        Assert.True(ServingRules.TryParseBatches(text, 25, out var servings));
        Assert.Equal((decimal)expected, servings);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("many")]
    public void TryParseBatches_NotANumber_IsRefused(string? text) => Assert.False(ServingRules.TryParseBatches(text, 25, out _));

    [Fact]
    public void TryParseBatches_TwentyEightDigits_GoesToTheLargestBatch()
    {
        Assert.True(ServingRules.TryParseBatches("9999999999999999999999999999", 25, out var servings));
        Assert.Equal(1000m, servings);
    }
}
