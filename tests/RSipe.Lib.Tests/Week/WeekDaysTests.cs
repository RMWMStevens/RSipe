using RSipe.Lib.Week;
using static RSipe.Lib.Tests.Week.WeekKit;

namespace RSipe.Lib.Tests.Week;

public sealed class WeekDaysTests
{
    [Fact]
    public void On_AMealOf5Days_IsCookedThenLeftoverThenFromTheFreezer()
    {
        WeekMeal[] meals = [Meal(1, 1, Monday, 5)];

        Assert.Equal([WeekEntryKind.Cooked], Kinds(meals, 0));
        Assert.Equal([WeekEntryKind.Leftover], Kinds(meals, 1));
        Assert.Equal([WeekEntryKind.Leftover], Kinds(meals, 2));
        Assert.Equal([WeekEntryKind.FromFreezer], Kinds(meals, 3));
        Assert.Equal([WeekEntryKind.FromFreezer], Kinds(meals, 4));
        Assert.Empty(Kinds(meals, 5));
    }

    [Fact]
    public void On_SeveralMealsOnADay_ListsTheCookedOnesFirst()
    {
        WeekMeal[] meals = [Meal(1, 1, Monday.AddDays(-1), 2), Meal(2, 2, Monday), Meal(3, 3, Monday)];

        var entries = WeekDays.On(meals, Monday);

        Assert.Equal([2, 3, 1], entries.Select(entry => entry.Meal.Id));
        Assert.Equal([WeekEntryKind.Cooked, WeekEntryKind.Cooked, WeekEntryKind.Leftover], entries.Select(entry => entry.Kind));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(6, 0)]
    [InlineData(7, 7)]
    [InlineData(21, 21)]
    [InlineData(-1, -7)]
    [InlineData(-7, -7)]
    [InlineData(-8, -14)]
    public void WeekShift_IsTheFirstDayOfTheWeekThatHoldsTheDay(int daysAfterToday, int shift) =>
        Assert.Equal(shift, WeekDays.WeekShift(Monday, Monday.AddDays(daysAfterToday)));

    private static WeekEntryKind[] Kinds(WeekMeal[] meals, int offset) => [.. WeekDays.On(meals, Monday.AddDays(offset)).Select(entry => entry.Kind)];
}
