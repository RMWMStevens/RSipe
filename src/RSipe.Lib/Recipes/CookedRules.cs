namespace RSipe.Lib.Recipes;

/// <summary>
/// Which day a Cooked save may name. The sheet offers the last <see cref="PickDays"/> days, today included; the server
/// allows one more day at each end (<see cref="RoomDays"/>), because a device's today can differ from the server's
/// UTC today by a day. See docs/features/cooked-meals.md.
/// </summary>
public static class CookedRules
{
    /// <summary>The days the sheet offers: today and the 6 before it.</summary>
    public const int PickDays = 7;

    /// <summary>The room at each end of the server's window, for time zones.</summary>
    public const int RoomDays = 1;

    /// <summary>The first day the sheet offers.</summary>
    public static DateOnly EarliestPick(DateOnly today) => today.AddDays(-(PickDays - 1));

    /// <summary>True when the server accepts <paramref name="day"/> as the day of a save made on <paramref name="today"/> (UTC).</summary>
    public static bool Allows(DateOnly day, DateOnly today) =>
        day >= today.AddDays(-(PickDays - 1 + RoomDays)) && day <= today.AddDays(RoomDays);
}
