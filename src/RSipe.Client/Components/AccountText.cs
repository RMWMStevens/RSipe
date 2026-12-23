using System.Globalization;
using Microsoft.Extensions.Localization;
using RSipe.Client.Resources;
using RSipe.Client.Services;

namespace RSipe.Client.Components;

/// <summary>Texts built from parts, for the login pages and the import page.</summary>
public static class AccountText
{
    /// <summary>"Try again in a minute.", "in 12 minutes" or "in 3 hours", from a 429's Retry-After.</summary>
    public static string TryAgain(IStringLocalizer<Strings> text, TimeSpan? wait)
    {
        if (wait is not { } time || time <= TimeSpan.FromMinutes(1))
            return text["TryAgainInAMinute"];

        return time < TimeSpan.FromHours(2)
            ? text["TryAgainInMinutes", (int)Math.Ceiling(time.TotalMinutes)]
            : text["TryAgainInHours", (int)Math.Ceiling(time.TotalHours)];
    }

    /// <summary>"active today", "active 5 Dec" or "not active yet", in the device's time zone.</summary>
    public static string Active(IStringLocalizer<Strings> text, DateTime? utc) =>
        utc is { } time ? Active(text, BrowserToday.DayAt(time), BrowserToday.Get()) : text["NotActiveYet"];

    /// <summary>The same from two days on the device's clock. It needs no JavaScript, so a test can call it.</summary>
    public static string Active(IStringLocalizer<Strings> text, DateOnly day, DateOnly today) =>
        day == today ? text["ActiveToday"] : text["ActiveOn", ShortDate(day)];

    /// <summary>A short date such as "5 Dec", in the device's time zone.</summary>
    public static string ShortDate(DateTime utc) => ShortDate(BrowserToday.DayAt(utc));

    private static string ShortDate(DateOnly day) => day.ToString("d MMM", CultureInfo.CurrentCulture);

    /// <summary>"1 request" or "3 requests", for the requests to join that wait.</summary>
    public static string JoinRequests(IStringLocalizer<Strings> text, int count) =>
        count == 1 ? text["JoinRequestOne"] : text["JoinRequestMany", count];
}
