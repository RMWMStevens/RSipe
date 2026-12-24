using RSipe.Lib.Week;

namespace RSipe.Lib.Tests.Week;

/// <summary>The limits of a ready-to-eat item and a note on a day (R28, R29).</summary>
public sealed class DayEntryRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 8);

    [Theory]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(-6, true)]
    [InlineData(-7, false)]
    public void ShowsEaten_OnItsDayAndTheSixAfter(int fromToday, bool expected) =>
        Assert.Equal(expected, DayEntryRules.ShowsEaten(Today.AddDays(fromToday), Today));

    [Theory]
    [InlineData(WeekRules.WindowDays, true)]
    [InlineData(-WeekRules.WindowDays, true)]
    [InlineData(WeekRules.WindowDays + 1, false)]
    [InlineData(-WeekRules.WindowDays - 1, false)]
    public void AllowsDay_WithinTheWindowOfAMeal(int fromToday, bool expected) =>
        Assert.Equal(expected, DayEntryRules.AllowsDay(Today.AddDays(fromToday), Today));

    [Theory]
    [InlineData("Takeaway", true)]
    [InlineData("A", true)]
    [InlineData("", false)]
    [InlineData("See https://example.com", false)]
    [InlineData("x@example.com", false)]
    [InlineData("Call 0612345678", false)]
    [InlineData("Two\nlines", false)]
    public void TextProblem_IsTheRuleOfAReadyItemsName(string text, bool allowed)
    {
        var problem = DayEntryRules.TextProblem(text);

        Assert.Equal(allowed, problem is null);
        Assert.Equal(allowed ? null : "text", problem?.Field);
    }
}
