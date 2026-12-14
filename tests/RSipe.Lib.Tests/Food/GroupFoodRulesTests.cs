using System.Text.Json;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using static RSipe.Lib.Tests.Food.FoodKit;

namespace RSipe.Lib.Tests.Food;

// How a member's own rules and the part of their default group make one set of rules, and how a report names the group.
public sealed class GroupFoodRulesTests
{
    private static GroupFoodRulePart Part(
        DietLevel? diet = null, Allergens allergens = Allergens.None, params IngredientName[] avoid) =>
        new(7, "Home", diet, allergens, avoid);

    [Theory]
    [InlineData(null, null, null)]
    [InlineData(DietLevel.Vegetarian, null, DietLevel.Vegetarian)]
    [InlineData(null, DietLevel.Vegan, DietLevel.Vegan)]
    [InlineData(DietLevel.Vegetarian, DietLevel.Vegan, DietLevel.Vegan)]
    [InlineData(DietLevel.Vegan, DietLevel.Vegetarian, DietLevel.Vegan)]
    [InlineData(DietLevel.Vegetarian, DietLevel.Vegetarian, DietLevel.Vegetarian)]
    public void Strictest_PicksTheStricterDiet_AndNoneWhenBothAreNone(DietLevel? first, DietLevel? second, DietLevel? expected)
    {
        Assert.Equal(expected, FoodRuleMerge.Strictest(first, second));
        Assert.Equal(expected, FoodRuleMerge.Strictest(second, first));
    }

    [Fact]
    public void Merge_WithoutAGroupPart_IsTheMemberRules()
    {
        var mine = Rules(DietLevel.Vegan, Allergens.Milk, [Cumin], [Mushroom]);

        Assert.Same(mine, FoodRuleMerge.Merge(mine, null));
    }

    [Fact]
    public void Merge_TakesTheStrictestDiet_EveryAllergen_AndEveryAvoidedIngredientOnce()
    {
        var mine = Rules(DietLevel.Vegetarian, Allergens.Milk, [Cumin], [Mushroom]);

        var merged = FoodRuleMerge.Merge(mine, Part(DietLevel.Vegan, Allergens.Peanuts, Cumin, Chicken));

        Assert.Equal(DietLevel.Vegan, merged.Diet);
        Assert.Equal(Allergens.Milk | Allergens.Peanuts, merged.AvoidAllergens);
        Assert.Equal([Cumin, Chicken], merged.AvoidIngredients);
    }

    [Fact]
    public void Merge_KeepsTheDislikesOfTheMemberAlone()
    {
        var merged = FoodRuleMerge.Merge(Rules(dislike: [Mushroom]), Part(avoid: [Cumin]));

        Assert.Equal([Mushroom], merged.DislikeIngredients);
    }

    [Fact]
    public void Merged_OfCheckedRules_IsTheSameMerge()
    {
        var checkedRules = new CheckedFoodRules(Rules(allergens: Allergens.Milk), Part(DietLevel.Vegetarian));

        Assert.Equal(DietLevel.Vegetarian, checkedRules.Merged.Diet);
        Assert.Equal(Allergens.Milk, checkedRules.Merged.AvoidAllergens);
    }

    [Fact]
    public void CheckedRules_AsJson_KeepTheGroupPartAndLeaveTheMergeOut()
    {
        var checkedRules = new CheckedFoodRules(Rules(allergens: Allergens.Milk), Part(DietLevel.Vegetarian, Allergens.Peanuts, Chicken));

        var json = JsonSerializer.Serialize(checkedRules, RSipeJsonContext.Default.CheckedFoodRules);
        var back = JsonSerializer.Deserialize(json, RSipeJsonContext.Default.CheckedFoodRules)!;

        Assert.DoesNotContain("merged", json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Home", back.Group!.GroupName);
        Assert.Equal(Allergens.Peanuts, back.Group.AvoidAllergens);
        Assert.Equal(Allergens.Milk, back.Mine.AvoidAllergens);
    }

    [Fact]
    public void Of_ALineOnlyTheGroupAvoids_IsFromTheGroup_WithNoReasons()
    {
        var checkedRules = new CheckedFoodRules(Rules(allergens: Allergens.Milk), Part(DietLevel.Vegetarian, Allergens.Peanuts, Cumin));

        var report = FoodRuleReport.Of(checkedRules, [Applied(Rice), Applied(Chicken), Applied(Cumin)]);

        Assert.Equal("Home", report.GroupName);
        Assert.Equal(FoodRuleStatus.Fits, report.Check(0).Status);
        foreach (var position in new[] { 1, 2 })
        {
            var check = report.Check(position);
            Assert.Equal(FoodRuleStatus.Avoid, check.Status);
            Assert.True(check.FromGroup);
            Assert.False(check.BreaksDiet);
            Assert.False(check.Named);
            Assert.Equal(Allergens.None, check.Allergens);
        }
    }

    [Fact]
    public void Of_ALineTheMemberAvoidsToo_ReadsAsForTheMemberAlone()
    {
        // The member avoids milk; the group avoids milk and cumin: butter is the member's own avoid.
        var checkedRules = new CheckedFoodRules(Rules(allergens: Allergens.Milk), Part(allergens: Allergens.Milk | Allergens.Peanuts, avoid: [Cumin]));

        var report = FoodRuleReport.Of(checkedRules, [Applied(Butter)]);

        var check = report.Check(0);
        Assert.Equal(FoodRuleStatus.Avoid, check.Status);
        Assert.False(check.FromGroup);
        Assert.Equal(Allergens.Milk, check.Allergens);
    }

    [Fact]
    public void Of_ADislikeThatTheGroupAvoids_IsAnAvoidFromTheGroup()
    {
        var checkedRules = new CheckedFoodRules(Rules(dislike: [Mushroom]), Part(avoid: [Mushroom]));

        var check = FoodRuleReport.Of(checkedRules, [Applied(Mushroom)]).Check(0);

        Assert.Equal(FoodRuleStatus.Avoid, check.Status);
        Assert.True(check.FromGroup);
    }

    [Fact]
    public void Of_AGroupPartThatAddsNothing_GivesTheSameChecksAsTheMemberAlone()
    {
        var mine = Rules(allergens: Allergens.Milk, avoid: [Cumin], dislike: [Mushroom]);
        var lines = new[] { Applied(Rice), Applied(Butter), Applied(Cumin), Applied(Pesto), Applied(Mushroom) };

        var withGroup = FoodRuleReport.Of(new CheckedFoodRules(mine, Part()), lines);
        var alone = FoodRuleReport.Of(mine, lines);

        Assert.Equal(alone.Checks, withGroup.Checks);
    }

    [Fact]
    public void Of_NoRulesAnywhere_IsTheEmptyReport()
    {
        var report = FoodRuleReport.Of(new CheckedFoodRules(FoodRules.None, Part()), [Applied(Chicken)]);

        Assert.True(report.IsEmpty);
        Assert.Null(report.GroupName);
    }

    [Fact]
    public void StrikesIn_AnIngredientOnlyTheGroupAvoids_IsStruck()
    {
        var report = FoodRuleReport.Of(new CheckedFoodRules(FoodRules.None, Part(avoid: [Cumin])), [Applied(Rice), Applied(Cumin)]);

        Assert.Single(report.StrikesIn("Fry the cumin."));
    }

    [Fact]
    public void Pick_AMergedVegetarianDiet_PicksTheVegetarianVariation()
    {
        var recipe = FoodKit.Recipe([Rice, Chicken], ["Cook."], Variation("Vegetarian", VariationCode.Vegetarian, [Replace(1, Rice)]));
        var checkedRules = new CheckedFoodRules(FoodRules.None, Part(DietLevel.Vegetarian));

        Assert.Equal(0, FitVariation.Pick(FoodRules.None, recipe, "en"));
        Assert.Equal(1, FitVariation.Pick(checkedRules.Merged, recipe, "en"));
    }
}
