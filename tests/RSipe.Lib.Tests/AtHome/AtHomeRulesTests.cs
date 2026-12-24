using RSipe.Lib.AtHome;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.AtHome;

/// <summary>The rules of an At home item: the pack size, the ready-to-eat name and the step.</summary>
public sealed class AtHomeRulesTests
{
    [Theory]
    [InlineData(Unit.Gram)]
    [InlineData(Unit.Millilitre)]
    [InlineData(Unit.Piece)]
    public void Problem_AddIngredient_WithAPackUnit_ReturnsNull(Unit unit) =>
        Assert.Null(AtHomeRules.Problem(new AtHomeAddRequest(1, null, 250, unit, true)));

    [Fact]
    public void Problem_AddIngredient_WithoutAPack_ReturnsNull() =>
        Assert.Null(AtHomeRules.Problem(new AtHomeAddRequest(1, null, null, null, false)));

    [Fact]
    public void Problem_AddIngredient_WithAnotherUnit_ReturnsTheError() =>
        Assert.Equal(new RuleError("packUnit", RecipeRule.UnknownValue), AtHomeRules.Problem(new AtHomeAddRequest(1, null, 250, Unit.Tablespoon, false)));

    [Fact]
    public void Problem_AddIngredient_WithAnAmountButNoUnit_ReturnsTheError() =>
        Assert.Equal(new RuleError("packUnit", RecipeRule.Required), AtHomeRules.Problem(new AtHomeAddRequest(1, null, 250, null, false)));

    [Fact]
    public void Problem_AddIngredient_WithAZeroAmount_ReturnsTheError() =>
        Assert.Equal(new RuleError("packAmount", RecipeRule.OutOfRange), AtHomeRules.Problem(new AtHomeAddRequest(1, null, 0, Unit.Gram, false)));

    [Fact]
    public void Problem_AddIngredient_WithAnAmountOverTheMax_ReturnsTheError()
    {
        var max = (int)RecipeRules.AmountMax;

        Assert.Null(AtHomeRules.Problem(new AtHomeAddRequest(1, null, max, Unit.Gram, false)));
        Assert.Equal(new RuleError("packAmount", RecipeRule.OutOfRange), AtHomeRules.Problem(new AtHomeAddRequest(1, null, max + 1, Unit.Gram, false)));
    }

    [Fact]
    public void Problem_Add_WithAnIngredientAndAName_ReturnsTheError() =>
        Assert.Equal(new RuleError("name", RecipeRule.UnknownValue), AtHomeRules.Problem(new AtHomeAddRequest(1, "pizza", null, null, false)));

    [Fact]
    public void Problem_AddReady_WithAGoodName_ReturnsNull() =>
        Assert.Null(AtHomeRules.Problem(new AtHomeAddRequest(null, "Frozen pizza", null, null, false)));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Problem_AddReady_WithAnEmptyName_ReturnsTheError(string name) =>
        Assert.Equal(new RuleError("name", RecipeRule.Required), AtHomeRules.Problem(new AtHomeAddRequest(null, name, null, null, false)));

    [Fact]
    public void Problem_AddReady_WithALongName_ReturnsTheError() =>
        Assert.Equal(new RuleError("name", RecipeRule.TooLong), AtHomeRules.Problem(new AtHomeAddRequest(null, new string('a', 61), null, null, false)));

    [Fact]
    public void Problem_AddReady_WithTwoLines_ReturnsTheError() =>
        Assert.Equal(new RuleError("name", RecipeRule.ControlCharacters), AtHomeRules.Problem(new AtHomeAddRequest(null, "a\nb", null, null, false)));

    [Fact]
    public void Problem_AddReady_WithALink_ReturnsTheError() =>
        Assert.Equal(RecipeRule.LinkInText, AtHomeRules.Problem(new AtHomeAddRequest(null, "see https://example.com", null, null, false))!.Rule);

    [Fact]
    public void Problem_AddReady_WithAnEmailAddress_ReturnsTheError() =>
        Assert.Equal(RecipeRule.EmailInText, AtHomeRules.Problem(new AtHomeAddRequest(null, "mail a@example.com", null, null, false))!.Rule);

    [Fact]
    public void Problem_AddReady_WithAPack_ReturnsTheError() =>
        Assert.Equal(new RuleError("packAmount", RecipeRule.UnknownValue), AtHomeRules.Problem(new AtHomeAddRequest(null, "pizza", 250, Unit.Gram, false)));

    [Fact]
    public void Problem_AddReady_WithAFreezerTick_ReturnsTheError() =>
        Assert.Equal(new RuleError("inFreezer", RecipeRule.UnknownValue), AtHomeRules.Problem(new AtHomeAddRequest(null, "pizza", null, null, true)));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Problem_Add_WithACountUnderOne_ReturnsTheError(int count) =>
        Assert.Equal(new RuleError("count", RecipeRule.OutOfRange), AtHomeRules.Problem(new AtHomeAddRequest(1, null, 250, Unit.Gram, true, count)));

    [Fact]
    public void Problem_Add_WithACountOverTheMax_ReturnsTheError() =>
        Assert.Equal(new RuleError("count", RecipeRule.TooMany), AtHomeRules.Problem(new AtHomeAddRequest(1, null, 250, Unit.Gram, true, 100)));

    [Fact]
    public void Problem_Add_WithACountAtTheMax_ReturnsNull() =>
        Assert.Null(AtHomeRules.Problem(new AtHomeAddRequest(1, null, 250, Unit.Gram, true, 99)));

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void Problem_Step_WithOnePack_ReturnsNull(int delta) =>
        Assert.Null(AtHomeRules.Problem(new AtHomeStepRequest(delta)));

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(-2)]
    public void Problem_Step_WithAnotherDelta_ReturnsTheError(int delta) =>
        Assert.Equal(new RuleError("delta", RecipeRule.OutOfRange), AtHomeRules.Problem(new AtHomeStepRequest(delta)));

    [Fact]
    public void Problem_Update_WithoutAPack_ReturnsNull() =>
        Assert.Null(AtHomeRules.Problem(new AtHomeUpdateRequest(null, null, false)));

    [Fact]
    public void Problem_Update_WithABadUnit_ReturnsTheError() =>
        Assert.Equal(new RuleError("packUnit", RecipeRule.UnknownValue), AtHomeRules.Problem(new AtHomeUpdateRequest(250, Unit.Pinch, false)));
}
