using RSipe.Lib.Recipes;
using RSipe.Lib.Week;
using static RSipe.Lib.Tests.Week.WeekKit;

namespace RSipe.Lib.Tests.Week;

public sealed class WeekThawTests
{
    private static readonly DateOnly Tomorrow = Monday.AddDays(3);

    [Fact]
    public void ForDay_FrozenPortionsOfAMealEatenTomorrow_AreListedWithTheirPeople()
    {
        var recipes = RecipeSet(Recipe(1, "Chili"));

        var items = WeekThaw.ForDay([Meal(1, 1, Monday, 5, people: 3)], recipes, Tomorrow);

        Assert.Equal([new ThawItem(ThawKind.Portions, 1, "Chili", null, 3)], items);
    }

    [Fact]
    public void ForDay_FrozenPortionsOfARecipeInPieces_HaveNoCount()
    {
        var recipes = RecipeSet(Recipe(1, "Cookies", YieldUnit.Pieces));

        var items = WeekThaw.ForDay([Meal(1, 1, Monday, 5, 3, 50)], recipes, Tomorrow);

        Assert.Equal(0, Assert.Single(items).Portions);
    }

    [Fact]
    public void ForDay_AMealStillInTheFridge_NeedsNothing()
    {
        var recipes = RecipeSet(Recipe(1, "Chili"));

        Assert.Empty(WeekThaw.ForDay([Meal(1, 1, Monday, 3)], recipes, Monday.AddDays(2)));
    }

    [Fact]
    public void ForDay_FrozenIngredientsOfAMealCookedTomorrow_AreListedByName()
    {
        var recipes = RecipeSet(Recipe(1, "Stew", ingredients: [(10, "minced beef"), (11, "peas")]));

        var items = WeekThaw.ForDay([Meal(1, 1, Tomorrow, 1, 4, 4, 11, 10)], recipes, Tomorrow);

        Assert.Equal(["minced beef", "peas"], items.Select(item => item.IngredientName));
        Assert.All(items, item => Assert.Equal(ThawKind.Ingredient, item.Kind));
    }

    [Fact]
    public void ForDay_AFrozenIngredientTheRecipeNoLongerHas_DropsOut()
    {
        var recipes = RecipeSet(Recipe(1, "Stew", ingredients: [(10, "minced beef")]));

        var items = WeekThaw.ForDay([Meal(1, 1, Tomorrow, 1, 4, 4, 10, 99)], recipes, Tomorrow);

        Assert.Equal(["minced beef"], items.Select(item => item.IngredientName));
    }

    [Fact]
    public void ForDay_AMealWhoseRecipeIsNotAvailable_IsLeftOut()
    {
        var recipes = RecipeSet(Recipe(1, "Chili", available: false), Recipe(2, "Soup"));

        var items = WeekThaw.ForDay([Meal(1, 1, Monday, 5), Meal(2, 3, Monday, 5)], recipes, Tomorrow);

        Assert.Empty(items);
    }

    [Fact]
    public void ForDay_ListsPortionsFirst_ThenIngredients_EachByRecipeName()
    {
        var recipes = RecipeSet(Recipe(1, "Zucchini bake"), Recipe(2, "Apple stew"), Recipe(3, "Curry", ingredients: [(10, "rice")]));
        WeekMeal[] meals = [Meal(1, 1, Monday, 5), Meal(2, 2, Monday, 5), Meal(3, 3, Tomorrow, 1, 4, 4, 10)];

        var items = WeekThaw.ForDay(meals, recipes, Tomorrow);

        Assert.Equal(["Apple stew", "Zucchini bake", "Curry"], items.Select(item => item.RecipeName));
    }
}
