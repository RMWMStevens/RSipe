using System.Globalization;
using Microsoft.Extensions.Localization;
using RSipe.Client.Resources;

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
    public static string Active(IStringLocalizer<Strings> text, DateTime? utc)
    {
        if (utc is not { } time)
            return text["NotActiveYet"];

        return time.ToLocalTime().Date == DateTime.Now.Date ? text["ActiveToday"] : text["ActiveOn", ShortDate(time)];
    }

    /// <summary>A short date such as "5 Dec", in the device's time zone.</summary>
    public static string ShortDate(DateTime utc) => utc.ToLocalTime().ToString("d MMM", CultureInfo.CurrentCulture);
}
