using System.Globalization;
using Microsoft.Extensions.Localization;
using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Client.Resources;

namespace RSipe.App.Tests;

/// <summary>"active today" and its siblings on the People page, from the days the browser names.</summary>
public sealed class AccountTextTests
{
    private static readonly IStringLocalizer<Strings> English = new EnglishWords();
    private static readonly DateOnly Today = new(2026, 12, 22);

    [Fact]
    public void Active_OnTheDevicesDay_SaysToday()
    {
        Assert.Equal("active today", AccountText.Active(English, Today, Today));
    }

    [Fact]
    public void Active_OnTheDayBefore_SaysThatDay()
    {
        var day = Today.AddDays(-1);

        var text = AccountText.Active(English, day, Today);

        Assert.Equal($"active {day.ToString("d MMM", CultureInfo.CurrentCulture)}", text);
    }

    [Fact]
    public void Active_WithoutADay_SaysNotYet()
    {
        Assert.Equal("not active yet", AccountText.Active(English, null, Today));
    }
}
