using RSipe.Lib.Shopping;
using RSipe.Lib.Week;
using static RSipe.Lib.Tests.Week.WeekKit;

namespace RSipe.Lib.Tests.Week;

public sealed class WeekShoppingTests
{
    private static readonly DateOnly Sunday = Monday.AddDays(6);

    private static (int Added, int Changed, int Same) Counts(WeekShoppingResult result) => (result.Added, result.Changed, result.Same);

    [Fact]
    public void AddTo_PutsEachRecipeCookedInTheDaysOnTheListAtItsServings()
    {
        var list = new ShoppingList();
        var recipes = RecipeSet(Recipe(1, "Chili"), Recipe(2, "Soup"));

        var result = WeekShopping.AddTo(list.Set, [Meal(1, 2, Monday.AddDays(2), servings: 6), Meal(2, 1, Monday, servings: 4)], recipes, Monday, Sunday);

        Assert.Equal((2, 0, 0), Counts(result));
        Assert.Equal([new ShoppingPick(1, 4), new ShoppingPick(2, 6)], list.Picks);
    }

    [Fact]
    public void AddTo_ARecipeCookedTwice_GetsTheSum()
    {
        var list = new ShoppingList();
        var recipes = RecipeSet(Recipe(1, "Chili"));

        WeekShopping.AddTo(list.Set, [Meal(1, 1, Monday, servings: 4), Meal(2, 1, Monday.AddDays(4), servings: 8)], recipes, Monday, Sunday);

        Assert.Equal([new ShoppingPick(1, 12)], list.Picks);
    }

    [Fact]
    public void AddTo_ARecipeOnTheListAlready_TakesTheseServings_AndASecondTapChangesNothing()
    {
        var list = new ShoppingList([new ShoppingPick(1, 2)], []);
        var recipes = RecipeSet(Recipe(1, "Chili"));
        WeekMeal[] meals = [Meal(1, 1, Monday, servings: 6)];

        var first = WeekShopping.AddTo(list.Set, meals, recipes, Monday, Sunday);
        var second = WeekShopping.AddTo(list.Set, meals, recipes, Monday, Sunday);

        Assert.Equal((0, 1, 0), Counts(first));
        Assert.Equal((0, 0, 1), Counts(second));
        Assert.Equal([new ShoppingPick(1, 6)], list.Picks);
    }

    [Fact]
    public void AddTo_LeavesOutAMealCookedOutsideTheDays_AndOneWhoseRecipeIsNotAvailable()
    {
        var list = new ShoppingList();
        var recipes = RecipeSet(Recipe(1, "Chili"), Recipe(2, "Soup", available: false), Recipe(3, "Pie"));
        WeekMeal[] meals = [Meal(1, 1, Monday.AddDays(-1)), Meal(2, 2, Monday), Meal(3, 3, Sunday.AddDays(1)), Meal(4, 3, Sunday)];

        WeekShopping.AddTo(list.Set, meals, recipes, Monday, Sunday);

        Assert.Equal([3], list.Picks.Select(pick => pick.RecipeId));
    }

    [Fact]
    public void AddTo_AFullList_NamesTheRecipesItHadNoRoomFor()
    {
        var list = new ShoppingList(Enumerable.Range(100, ShoppingList.Max).Select(id => new ShoppingPick(id, 2)), []);
        var recipes = RecipeSet(Recipe(1, "Chili"), Recipe(2, "Soup"));

        var result = WeekShopping.AddTo(list.Set, [Meal(1, 1, Monday), Meal(2, 2, Monday.AddDays(1))], recipes, Monday, Sunday);

        Assert.Equal(["Chili", "Soup"], result.NotAdded);
        Assert.Equal(ShoppingList.Max, list.Picks.Count);
    }

    [Fact]
    public void AddTo_ASumPastTheLimit_StopsAtTheLimit()
    {
        var list = new ShoppingList();
        var recipes = RecipeSet(Recipe(1, "Feast"));

        WeekShopping.AddTo(list.Set, [Meal(1, 1, Monday, servings: 800), Meal(2, 1, Monday.AddDays(1), servings: 800)], recipes, Monday, Sunday);

        Assert.Equal(1000, Assert.Single(list.Picks).Servings);
    }
}
