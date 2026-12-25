using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using static RSipe.Lib.Tests.Food.FoodKit;

namespace RSipe.Lib.Tests.Food;

// The rules of guests without an account: how two sets add up, how one is stopped, and how a report names them.
public sealed class GuestRulesTests
{
    [Fact]
    public void With_TakesTheStrictestDiet_EveryAllergen_AndEveryIngredientOnce()
    {
        var sum = new GuestRules(DietLevel.Vegetarian, Allergens.Milk, [Cumin])
            .With(new GuestRules(DietLevel.Vegan, Allergens.Peanuts, [Cumin, Chicken]));

        Assert.Equal((DietLevel.Vegan, Allergens.Milk | Allergens.Peanuts), (sum.Diet, sum.Allergens));
        Assert.Equal([Cumin, Chicken], sum.Without);
    }

    [Fact]
    public void Except_StopsOnlyTheNamedRules_AndADietInItStopsAnyDiet()
    {
        var rules = new GuestRules(DietLevel.Vegan, Allergens.Milk | Allergens.Peanuts, [Cumin, Chicken]);

        var allergen = rules.Except(new GuestRules(null, Allergens.Milk, []));
        var rest = rules.Except(new GuestRules(DietLevel.Fish, Allergens.None, [Cumin]));

        Assert.Equal((DietLevel.Vegan, Allergens.Peanuts), (allergen.Diet, allergen.Allergens));
        Assert.Equal([Cumin, Chicken], allergen.Without);
        Assert.Equal((null, Allergens.Milk | Allergens.Peanuts), (rest.Diet, rest.Allergens));
        Assert.Equal([Chicken], rest.Without);
    }

    [Fact]
    public void Stricter_AddsTheGuestRules_AndKeepsTheDislikes()
    {
        var member = Rules(DietLevel.Vegetarian, Allergens.Milk, [Cumin], [Mushroom]);

        var all = new GuestRules(DietLevel.Vegan, Allergens.Gluten, [Cumin, Chicken]).Stricter(member);

        Assert.Equal((DietLevel.Vegan, Allergens.Milk | Allergens.Gluten), (all.Diet, all.AvoidAllergens));
        Assert.Equal([Cumin, Chicken], all.AvoidIngredients);
        Assert.Equal([Mushroom], all.DislikeIngredients);
    }

    [Theory]
    [InlineData(false, OtherReasonKind.Filters)]
    [InlineData(true, OtherReasonKind.MealGuests)]
    public void Report_ALineTheGuestsAvoid_IsAvoided_AndSaysWhereTheRuleIsFrom(bool ofMeal, OtherReasonKind expected)
    {
        var rules = new CheckedFoodRules(Rules(), null) { Guests = new GuestRules(null, Allergens.Milk, []), GuestsOfMeal = ofMeal };

        var checks = FoodRuleReport.Of(rules, [Applied(Butter), Applied(Rice)]).Checks;

        Assert.Equal([FoodRuleStatus.Avoid, FoodRuleStatus.Fits], checks.Select(check => check.Status));
        Assert.Equal(expected, Assert.Single(checks[0].Others!).Kind);
    }
}
