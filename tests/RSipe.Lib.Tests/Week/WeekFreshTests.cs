using RSipe.Lib.Week;
using static RSipe.Lib.Tests.Week.WeekKit;

namespace RSipe.Lib.Tests.Week;

public sealed class WeekFreshTests
{
    private const ShoppingDays WedSat = ShoppingDays.Wednesday | ShoppingDays.Saturday;

    // Monday is 14 December 2026 (WeekKit).
    private static readonly DateOnly Wednesday = Monday.AddDays(2);
    private static readonly DateOnly Friday = Monday.AddDays(4);
    private static readonly DateOnly Saturday = Monday.AddDays(5);
    private static readonly DateOnly Sunday = Monday.AddDays(6);

    private static FreshLine Line(int id, string name, int? days) => new(id, name, days);

    [Fact]
    public void ForMeal_ExactlyDaysFreshAfterTheBuyingDay_DoesNotWarn()
    {
        // Cooked Friday, bought Wednesday: 2 days on, and the ingredient keeps 2 days after the buying day.
        var meal = Meal(1, 1, Friday);

        Assert.Empty(WeekFresh.ForMeal(meal, [Line(1, "salmon", 2)], WedSat, Monday, Monday));
    }

    [Fact]
    public void ForMeal_OneDayMoreThanDaysFresh_WarnsWithTheLatestBuyingDay()
    {
        var meal = Meal(1, 1, Friday);

        var warning = Assert.Single(WeekFresh.ForMeal(meal, [Line(1, "salmon", 1)], WedSat, Monday, Monday));

        Assert.Equal(new FreshWarning(1, "salmon", Friday.AddDays(-1)), warning);
    }

    [Fact]
    public void ForMeal_DaysFreshZero_WarnsFromOneDayAfterTheBuyingDay()
    {
        // Mince keeps 0 days after the buying day: cooked Sunday, bought Saturday, it warns.
        Assert.Single(WeekFresh.ForMeal(Meal(1, 1, Sunday), [Line(1, "mince", 0)], WedSat, Monday, Monday));
    }

    [Fact]
    public void ForMeal_CookedTheDayAfterALaterShoppingDay_CountsFromThatShoppingDay()
    {
        // Sunday's last shopping day is Saturday, not Wednesday: 1 day on, so 1 day fresh does not warn.
        var meal = Meal(1, 1, Sunday);

        Assert.Empty(WeekFresh.ForMeal(meal, [Line(1, "mince", 1)], WedSat, Monday, Monday));
        Assert.Single(WeekFresh.ForMeal(meal, [Line(1, "mince", 0)], WedSat, Monday, Monday));
    }

    [Fact]
    public void ForMeal_ALatestBuyingDayBeforeToday_ShowsToday()
    {
        // Shopping on Monday only, today is Sunday: a meal cooked today counts from Monday (6 days on),
        // so the latest buying day would be Saturday, before today. The shown day is today.
        var meal = Meal(1, 1, Sunday);

        var warning = Assert.Single(WeekFresh.ForMeal(meal, [Line(1, "salmon", 1)], ShoppingDays.Monday, Sunday, Monday));

        Assert.Equal(Sunday, warning.LatestBuyingDay);
    }

    [Fact]
    public void ForMeal_AMealCookedBeforeToday_KeepsTheComputedLatestBuyingDay()
    {
        // Last Friday's meal, today Monday: the buying day was last Wednesday (2 days on), so salmon warns.
        // The latest buying day was last Thursday, before today; a past meal keeps it, it is not clamped to today.
        var lastFriday = Monday.AddDays(-3);
        var meal = Meal(1, 1, lastFriday);

        var warning = Assert.Single(WeekFresh.ForMeal(meal, [Line(1, "salmon", 1)], WedSat, Monday, Monday.AddDays(-7)));

        Assert.Equal(lastFriday.AddDays(-1), warning.LatestBuyingDay);
    }

    [Fact]
    public void ForMeal_CookedOnAShoppingDay_CountsFromThatDayAndNeverWarns()
    {
        var meal = Meal(1, 1, Saturday);

        Assert.Empty(WeekFresh.ForMeal(meal, [Line(1, "mince", 0)], WedSat, Monday, Monday));
    }

    [Fact]
    public void ForMeal_AnIngredientTickedFromTheFreezer_NeverWarns()
    {
        var meal = Meal(1, 1, Friday, frozen: 1);

        Assert.Empty(WeekFresh.ForMeal(meal, [Line(1, "salmon", 1)], WedSat, Monday, Monday));
    }

    [Fact]
    public void ForMeal_WithoutDaysFreshOrWithoutARecipe_NeverWarns()
    {
        var meal = Meal(1, 1, Friday);

        Assert.Empty(WeekFresh.ForMeal(meal, [Line(1, "salt", null)], WedSat, Monday, Monday));
        Assert.Empty(WeekFresh.ForMeal(meal, [], WedSat, Monday, Monday));
        Assert.Empty(WeekFresh.ForMeal(meal, null, WedSat, Monday, Monday));
    }

    [Fact]
    public void ForMeal_TheSameIngredientOnTwoLines_WarnsOnce()
    {
        var meal = Meal(1, 1, Friday);

        var warning = Assert.Single(WeekFresh.ForMeal(meal, [Line(1, "salmon", 1), Line(1, "salmon", 1)], WedSat, Monday, Monday));

        Assert.Equal(1, warning.IngredientId);
    }

    [Fact]
    public void ForMeal_TwoIngredients_WarnsForBothOrderedByName()
    {
        var meal = Meal(1, 1, Friday);

        var warnings = WeekFresh.ForMeal(meal, [Line(2, "spinach", 1), Line(1, "salmon", 1)], WedSat, Monday, Monday);

        Assert.Equal([1, 2], warnings.Select(warning => warning.IngredientId));
    }

    [Fact]
    public void ForMeal_WithoutShoppingDays_CountsFromTodayOnTheWeekThatHoldsTodayOnly()
    {
        // No shopping days: the buying day is today (Wednesday), so a Friday meal is 2 days on.
        var meal = Meal(1, 1, Friday);

        Assert.Single(WeekFresh.ForMeal(meal, [Line(1, "salmon", 1)], ShoppingDays.None, Wednesday, Monday));
        // A week that does not hold today warns nothing, earlier or later.
        Assert.Empty(WeekFresh.ForMeal(meal, [Line(1, "salmon", 1)], ShoppingDays.None, Wednesday, Monday.AddDays(7)));
        Assert.Empty(WeekFresh.ForMeal(meal, [Line(1, "salmon", 1)], ShoppingDays.None, Wednesday, Monday.AddDays(-7)));
    }

    [Fact]
    public void ForMeal_WithShoppingDays_AWeekLaterStillWarns()
    {
        var meal = Meal(1, 1, Friday.AddDays(7));

        Assert.Single(WeekFresh.ForMeal(meal, [Line(1, "salmon", 1)], WedSat, Monday, Monday.AddDays(7)));
    }

    [Fact]
    public void BuyingDay_IsTheLastShoppingDayUpToTheDay_AndTheDayItselfWithoutShoppingDays()
    {
        // Shop on Saturday, cook on the Wednesday after.
        Assert.Equal(Saturday, WeekFresh.BuyingDay(Wednesday.AddDays(7), ShoppingDays.Saturday));
        // Cooked on the shopping day.
        Assert.Equal(Saturday, WeekFresh.BuyingDay(Saturday, ShoppingDays.Saturday));
        Assert.Equal(Wednesday, WeekFresh.BuyingDay(Wednesday, ShoppingDays.None));
    }
}
