namespace RSipe.Lib.Offers;

/// <summary>
/// Whether an offer may show today: its dates include today, and its chain was fetched less than 24 hours ago.
/// The source's terms allow no price older than 24 hours. "Today" is the Amsterdam date the caller passes in.
/// </summary>
public static class OfferFreshness
{
    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);

    /// <summary>True when the chain's offers are young enough to show at <paramref name="now"/>.</summary>
    public static bool IsYoung(DateTime fetchedAt, DateTime now) => now - fetchedAt < MaxAge;

    /// <summary>True when the offer runs on <paramref name="today"/>: from its first day, and until its last day or no end.</summary>
    public static bool RunsOn(DateOnly? validFrom, DateOnly? validUntil, DateOnly today) =>
        validFrom is { } from && from <= today && (validUntil is null || today <= validUntil);
}
