using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using static RSipe.Lib.Tests.Food.FoodKit;

namespace RSipe.Lib.Tests.Food;

public sealed class FoodRuleReportTests
{
    [Fact]
    public void Of_NoRules_GivesAnEmptyReport()
    {
        var report = FoodRuleReport.Of(FoodRules.None, [Applied(Rice), Applied(Butter)]);

        Assert.True(report.IsEmpty);
        Assert.False(report.HasAvoid);
        Assert.Empty(report.StrikesIn("Melt the butter."));
        Assert.Equal(FoodRuleStatus.Fits, report.Check(0).Status);
    }

    [Fact]
    public void Of_EachLine_GetsItsOwnCheck_InTheOrderOfTheLines()
    {
        var rules = Rules(allergens: Allergens.Milk, avoid: [Cumin], dislike: [Mushroom]);

        var report = FoodRuleReport.Of(rules, [Applied(Rice), Applied(Butter), Applied(Cumin), Applied(Pesto), Applied(Mushroom)]);

        Assert.Equal(
            [FoodRuleStatus.Fits, FoodRuleStatus.Avoid, FoodRuleStatus.Avoid, FoodRuleStatus.Check, FoodRuleStatus.Dislike],
            report.Checks.Select(check => check.Status));
        Assert.Equal(2, report.AvoidCount);
        Assert.False(report.IsEmpty);
        Assert.Equal([Butter, Cumin], report.With(FoodRuleStatus.Avoid).Select(pair => pair.Line.Line.Ingredient));
    }

    [Fact]
    public void StrikesIn_AStepThatNamesAnAvoidedIngredient_GetsAStrikeWhereItStands()
    {
        var report = FoodRuleReport.Of(Rules(avoid: [Cumin]), [Applied(Rice), Applied(Cumin)]);

        var strikes = report.StrikesIn("Fry the cumin in oil, then add the rice.");

        var strike = Assert.Single(strikes);
        Assert.Equal(8, strike.Start);
        Assert.Equal("cumin".Length, strike.Length);
        Assert.Equal(Cumin, strike.Ingredient);
    }

    [Fact]
    public void StrikesIn_AnIngredientThatFits_GetsNoStrike()
    {
        var report = FoodRuleReport.Of(Rules(avoid: [Cumin]), [Applied(Rice), Applied(Cumin)]);

        Assert.Empty(report.StrikesIn("Cook the rice."));
    }

    [Fact]
    public void StrikesIn_AnAvoidedAllergen_StrikesTheIngredientsThatHaveIt_AndNotTheOthers()
    {
        var report = FoodRuleReport.Of(Rules(allergens: Allergens.Milk), [Applied(Butter), Applied(Oil)]);

        var strikes = report.StrikesIn("Melt the butter, add oil.");

        Assert.Equal([Butter], strikes.Select(strike => strike.Ingredient));
    }

    [Fact]
    public void StrikesIn_ANameThatContainsAnAvoidedName_IsNotStruckForIt()
    {
        var milk = new IngredientName(10, "melk", null, "milk", null, DietLevel.Vegetarian, Allergens.Milk);
        var coconutMilk = new IngredientName(11, "kokosmelk", null, "coconut milk", null, DietLevel.Vegan, Allergens.None);
        var report = FoodRuleReport.Of(Rules(allergens: Allergens.Milk), [Applied(coconutMilk), Applied(milk)]);

        var strikes = report.StrikesIn("Stir in the coconut milk, then the milk.");

        var strike = Assert.Single(strikes);
        Assert.Equal(milk, strike.Ingredient);
        Assert.Equal("Stir in the coconut milk, then the ".Length, strike.Start);
    }

    [Fact]
    public void StrikesIn_AnIngredientThatIsNotOnTheLines_IsNeverStruck()
    {
        // A variation that left the butter out has no butter line: its steps are not struck for it.
        var report = FoodRuleReport.Of(Rules(allergens: Allergens.Milk), [Applied(Oil)]);

        Assert.Empty(report.StrikesIn("Melt the butter."));
    }
}
