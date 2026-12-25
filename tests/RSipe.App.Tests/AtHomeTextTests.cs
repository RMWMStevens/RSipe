using Microsoft.Extensions.Localization;
using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Client.Resources;

namespace RSipe.App.Tests;

/// <summary>The days an item of the At home list is planned on, in words (R18).</summary>
public sealed class AtHomeTextTests
{
    private static readonly DateOnly Today = new(2026, 12, 15);

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(7)]
    public void Planned_NamesToday_AWeekday_AndALaterDayWithItsDate(int daysAfterToday)
    {
        var day = Today.AddDays(daysAfterToday);
        var expected = daysAfterToday == 0 ? "today" : daysAfterToday < 7 ? WeekText.Weekday(day) : WeekText.ShortDay(day);

        var text = AtHomeText.Planned(new EnglishAtHomeWords(), [day], Today);

        Assert.Equal($"Planned: {expected}", text);
    }

    private sealed class EnglishAtHomeWords : IStringLocalizer<AtHomeStrings>
    {
        private static readonly Dictionary<string, string> Texts = ResourceTexts.Read("AtHomeStrings.resx");

        public LocalizedString this[string name] => new(name, Texts[name]);

        public LocalizedString this[string name, params object[] arguments] => new(name, string.Format(Texts[name], arguments));

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
