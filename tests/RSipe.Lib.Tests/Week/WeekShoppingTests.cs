using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Shopping;
using RSipe.Lib.Week;
using static RSipe.Lib.Tests.Week.WeekKit;

namespace RSipe.Lib.Tests.Week;

public sealed class WeekShoppingTests
{
    private static readonly DateOnly Sunday = Monday.AddDays(6);

    private static (int Added, int Changed, int Same) Counts(WeekShoppingResult result) => (result.Added, result.Changed, result.Same);

    private static WeekShoppingResult Add(
        ShoppingList list, IEnumerable<WeekMeal> meals, Dictionary<int, WeekRecipe> recipes,
        ShoppingDays days = ShoppingDays.None, DateOnly? today = null, DateOnly? from = null, DateOnly? to = null) =>
        WeekShopping.AddTo(list.Set, meals, recipes, from ?? Monday, to ?? Sunday, days, today ?? Monday);

    [Fact]
    public void AddTo_PutsEachRecipeCookedInTheDaysOnTheListAtItsServings()
    {
        var list = new ShoppingList();
        var recipes = RecipeSet(Recipe(1, "Chili"), Recipe(2, "Soup"));

        var result = Add(list, [Meal(1, 2, Monday.AddDays(2), servings: 6), Meal(2, 1, Monday, servings: 4)], recipes);

        Assert.Equal((2, 0, 0), Counts(result));
        Assert.Equal([new ShoppingPick(1, 4), new ShoppingPick(2, 6)], list.Picks);
    }

    [Fact]
    public void AddTo_ARecipeCookedTwice_GetsTheSum()
    {
        var list = new ShoppingList();
        var recipes = RecipeSet(Recipe(1, "Chili"));

        Add(list, [Meal(1, 1, Monday, servings: 4), Meal(2, 1, Monday.AddDays(4), servings: 8)], recipes);

        Assert.Equal([new ShoppingPick(1, 12)], list.Picks);
    }

    [Fact]
    public void AddTo_ARecipeOnTheListAlready_TakesTheseServings_AndASecondTapChangesNothing()
    {
        var list = new ShoppingList([new ShoppingPick(1, 2)], []);
        var recipes = RecipeSet(Recipe(1, "Chili"));
        WeekMeal[] meals = [Meal(1, 1, Monday, servings: 6)];

        var first = Add(list, meals, recipes);
        var second = Add(list, meals, recipes);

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

        Add(list, meals, recipes);

        Assert.Equal([3], list.Picks.Select(pick => pick.RecipeId));
    }

    [Fact]
    public void AddTo_AFullList_NamesTheRecipesItHadNoRoomFor()
    {
        var list = new ShoppingList(Enumerable.Range(100, ShoppingList.Max).Select(id => new ShoppingPick(id, 2)), []);
        var recipes = RecipeSet(Recipe(1, "Chili"), Recipe(2, "Soup"));

        var result = Add(list, [Meal(1, 1, Monday), Meal(2, 2, Monday.AddDays(1))], recipes);

        Assert.Equal(["Chili", "Soup"], result.NotAdded);
        Assert.Equal(ShoppingList.Max, list.Picks.Count);
    }

    [Fact]
    public void AddTo_ASumPastTheLimit_StopsAtTheLimit()
    {
        var list = new ShoppingList();
        var recipes = RecipeSet(Recipe(1, "Feast"));

        Add(list, [Meal(1, 1, Monday, servings: 800), Meal(2, 1, Monday.AddDays(1), servings: 800)], recipes);

        Assert.Equal(1000, Assert.Single(list.Picks).Servings);
    }

    [Fact]
    public void AddTo_PassesTheMealsWithGuests_OfTheRecipesOnTheList()
    {
        // Room for two recipes.
        var list = new ShoppingList(Enumerable.Range(100, ShoppingList.Max - 2).Select(id => new ShoppingPick(id, 2)), []);
        var guests = new GuestRules(DietLevel.Vegan, Allergens.None, []);
        WeekMeal[] meals =
        [
            Meal(1, 1, Monday) with { Guests = guests },
            Meal(2, 1, Monday.AddDays(1)),
            Meal(3, 2, Monday.AddDays(2)),
            Meal(4, 3, Monday.AddDays(3)) with { Guests = guests },
        ];
        var passed = new List<(int Recipe, int[] Meals)>();

        WeekShopping.AddTo(list.Set, meals, RecipeSet(Recipe(1, "Chili"), Recipe(2, "Soup"), Recipe(3, "Pie")),
            Monday, Sunday, ShoppingDays.None, Monday, (recipe, ids) => passed.Add((recipe, ids)));

        Assert.Equal([1, 2], passed.Select(call => call.Recipe));
        Assert.Equal([1], passed[0].Meals);
        Assert.Empty(passed[1].Meals);
    }

    // Shopping on Mondays and Fridays: each cooking day takes the last of them on or before it.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(3, 0)]
    [InlineData(4, 4)]
    [InlineData(6, 4)]
    public void AddTo_WithShoppingDays_KeepsTheLastOneOnOrBeforeTheCookingDay(int cooked, int shopped)
    {
        var list = new ShoppingList();

        Add(list, [Meal(1, 1, Monday.AddDays(cooked))], RecipeSet(Recipe(1, "Chili")), ShoppingDays.Monday | ShoppingDays.Friday);

        Assert.Equal(Monday.AddDays(shopped), Assert.Single(list.Picks).ShoppingDay);
    }

    [Fact]
    public void AddTo_ARecipeCookedTwice_KeepsTheEarliestDay()
    {
        var list = new ShoppingList();

        Add(list, [Meal(2, 1, Monday.AddDays(5)), Meal(1, 1, Monday.AddDays(1))], RecipeSet(Recipe(1, "Chili")),
            ShoppingDays.Monday | ShoppingDays.Friday);

        Assert.Equal(Monday, Assert.Single(list.Picks).ShoppingDay);
    }

    [Fact]
    public void AddTo_ADayBeforeToday_IsNotKept_AndReplacesTheDayThePickHad()
    {
        var list = new ShoppingList([new ShoppingPick(1, 4, ShoppingDay: Monday.AddDays(4))], []);

        Add(list, [Meal(1, 1, Monday.AddDays(2))], RecipeSet(Recipe(1, "Chili")), ShoppingDays.Monday, today: Monday.AddDays(2));

        Assert.Null(Assert.Single(list.Picks).ShoppingDay);
    }

    [Fact]
    public void AddTo_AllDaysShownAndAWeekFurtherOn_KeepEachRecipesOwnDay()
    {
        var list = new ShoppingList();
        var next = Monday.AddDays(7);

        Add(list, [Meal(1, 1, next), Meal(2, 2, next.AddDays(5))], RecipeSet(Recipe(1, "Chili"), Recipe(2, "Soup")),
            ShoppingDays.Friday, from: next, to: next.AddDays(6));

        Assert.Equal([Monday.AddDays(4), next.AddDays(4)], list.Picks.Select(pick => pick.ShoppingDay!.Value));
    }

    [Fact]
    public void AddTo_WithoutShoppingDays_KeepsNoDay()
    {
        var list = new ShoppingList();

        Add(list, [Meal(1, 1, Monday.AddDays(3))], RecipeSet(Recipe(1, "Chili")));

        Assert.Null(Assert.Single(list.Picks).ShoppingDay);
    }
}
