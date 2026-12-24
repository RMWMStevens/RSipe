using System.Globalization;
using Microsoft.Extensions.Localization;
using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Client.Resources;

namespace RSipe.App.Tests;

/// <summary>The name of a day button in the meal form and the Cooked sheet.</summary>
public sealed class WeekTextTests
{
    private static readonly DateOnly Today = new(2026, 12, 15);

    [Theory]
    [InlineData(0, ", Today")]
    [InlineData(1, ", Tomorrow")]
    [InlineData(2, "")]
    [InlineData(-1, ", Yesterday")]
    [InlineData(-2, "")]
    public void DayChoice_StartsWithTheDate_AndNamesTheDaysAroundToday(int daysAfterToday, string suffix)
    {
        var day = Today.AddDays(daysAfterToday);

        var name = WeekText.DayChoice(new EnglishWeekWords(), day, Today);

        Assert.Equal(day.ToString("ddd d MMM", CultureInfo.CurrentCulture) + suffix, name);
    }

    private sealed class EnglishWeekWords : IStringLocalizer<WeekStrings>
    {
        private static readonly Dictionary<string, string> Texts = ResourceTexts.Read("WeekStrings.resx");

        public LocalizedString this[string name] => new(name, Texts[name]);

        public LocalizedString this[string name, params object[] arguments] => new(name, string.Format(Texts[name], arguments));

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
