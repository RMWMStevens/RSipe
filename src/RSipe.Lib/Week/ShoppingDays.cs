namespace RSipe.Lib.Week;

/// <summary>The days of the week a household shops on. The values are stored: never renumber them.</summary>
[Flags]
public enum ShoppingDays
{
    None = 0,
    Monday = 1,
    Tuesday = 2,
    Wednesday = 4,
    Thursday = 8,
    Friday = 16,
    Saturday = 32,
    Sunday = 64,
}
