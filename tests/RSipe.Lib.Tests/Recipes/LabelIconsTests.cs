using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class LabelIconsTests
{
    [Fact]
    public void Diet_EveryLevel_HasAPath()
    {
        foreach (var diet in Enum.GetValues<DietLevel>())
        {
            Assert.False(string.IsNullOrWhiteSpace(LabelIcons.Diet(diet)), $"{diet} has no icon");
        }
    }

    [Fact]
    public void Diet_VeganAndVegetarian_ShareTheLeaf_AndFishAndMeatHaveTheirOwn()
    {
        Assert.Equal(LabelIcons.Diet(DietLevel.Vegan), LabelIcons.Diet(DietLevel.Vegetarian));
        Assert.Equal(3, Enum.GetValues<DietLevel>().Select(LabelIcons.Diet).Distinct().Count());
    }

    [Fact]
    public void Allergen_EveryFlag_HasAPath()
    {
        foreach (var allergen in FoodRulesRules.SingleAllergens)
        {
            Assert.False(string.IsNullOrWhiteSpace(LabelIcons.Allergen(allergen)), $"{allergen} has no icon");
        }
    }

    [Fact]
    public void Allergen_EveryFlag_HasItsOwnIcon() =>
        Assert.Equal(FoodRulesRules.SingleAllergens.Count, FoodRulesRules.SingleAllergens.Select(LabelIcons.Allergen).Distinct().Count());

    [Fact]
    public void Allergen_ASetOfFlags_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => LabelIcons.Allergen(Allergens.Milk | Allergens.Eggs));
}
