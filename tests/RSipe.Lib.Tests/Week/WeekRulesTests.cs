using RSipe.Lib.Week;
using static RSipe.Lib.Tests.Week.WeekKit;

namespace RSipe.Lib.Tests.Week;

public sealed class WeekRulesTests
{
    private static WeekMealRequest Request(DateOnly? day = null, int days = 1, int people = 4, decimal servings = 4) =>
        new(null, 1, day ?? Monday, days, people, servings, []);

    [Fact]
    public void Problem_AFittingMeal_HasNone()
    {
        Assert.Null(WeekRules.Problem(Request(), Monday));
        Assert.Null(WeekRules.Problem(Request(days: WeekRules.DaysMax, people: WeekRules.PeopleMax, servings: 350), Monday));
    }

    [Theory]
    [InlineData(0, 4, 4, "days")]
    [InlineData(8, 4, 4, "days")]
    [InlineData(1, 0, 4, "people")]
    [InlineData(1, 51, 4, "people")]
    [InlineData(1, 4, 0, "servings")]
    [InlineData(1, 4, 1001, "servings")]
    public void Problem_NamesTheFieldThatBreaksARule(int days, int people, decimal servings, string field)
    {
        Assert.Equal(field, WeekRules.Problem(Request(days: days, people: people, servings: servings), Monday));
    }

    [Fact]
    public void Problem_NoListOfTickedIngredients_IsFrozen()
    {
        var request = Request() with { FrozenIngredientIds = null! };

        Assert.Equal("frozen", WeekRules.Problem(request, Monday));
    }

    [Fact]
    public void Problem_ADayFarFromToday_IsTheDay()
    {
        Assert.Null(WeekRules.Problem(Request(Monday.AddDays(WeekRules.WindowDays)), Monday));
        Assert.Equal("day", WeekRules.Problem(Request(Monday.AddDays(WeekRules.WindowDays + 1)), Monday));
        Assert.Equal("day", WeekRules.Problem(Request(Monday.AddDays(-WeekRules.WindowDays - 1)), Monday));
    }

    [Fact]
    public void Covers_IsTrueFromTheCookingDayToTheLastDay()
    {
        var meal = Meal(1, 1, Monday, 3);

        Assert.False(meal.Covers(Monday.AddDays(-1)));
        Assert.True(meal.Covers(Monday));
        Assert.True(meal.Covers(Monday.AddDays(2)));
        Assert.False(meal.Covers(Monday.AddDays(3)));
        Assert.Equal(Monday.AddDays(2), meal.LastDay);
    }
}
