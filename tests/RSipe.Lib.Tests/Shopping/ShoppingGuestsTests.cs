using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;

namespace RSipe.Lib.Tests.Shopping;

public sealed class ShoppingGuestsTests
{
    private static readonly IngredientName Leek = new(13, "prei", null, "leek", null, DietLevel.Vegan, Allergens.None);
    private static readonly FoodRules Mine = new(null, Allergens.Eggs, [], []);

    private static readonly Dictionary<int, GuestRules> Meals = new()
    {
        [1] = new(DietLevel.Vegetarian, Allergens.Milk, []),
        [2] = new(DietLevel.Vegan, Allergens.Nuts, [Leek]),
    };

    [Fact]
    public void Stricter_OfTwoMeals_CountsTheRulesOfBoth()
    {
        var rules = new ShoppingGuests(null, [1, 2]).Stricter(Mine, Meals);

        Assert.Equal(DietLevel.Vegan, rules.Diet);
        Assert.Equal(Allergens.Eggs | Allergens.Milk | Allergens.Nuts, rules.AvoidAllergens);
        Assert.Equal(Leek, Assert.Single(rules.AvoidIngredients));
    }

    [Fact]
    public void Stricter_OfAMealThatIsNotKnown_AddsOnlyTheRecipePagesRules()
    {
        var rules = new ShoppingGuests(new GuestRules(null, Allergens.Fish, []), [9]).Stricter(Mine, Meals);

        Assert.Null(rules.Diet);
        Assert.Equal(Allergens.Eggs | Allergens.Fish, rules.AvoidAllergens);
        Assert.Empty(rules.AvoidIngredients);
    }
}
