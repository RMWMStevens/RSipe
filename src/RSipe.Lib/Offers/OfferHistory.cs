namespace RSipe.Lib.Offers;

/// <summary>
/// The offers a chain keeps for days gone by. A meal can be marked as cooked up to 7 days back, with 1 for time
/// zones, and its shopping day lies at most 6 days before that: 15 days together.
/// </summary>
public static class OfferHistory
{
    public const int KeptDays = 15;

    /// <summary>
    /// Returns the past offers of a chain after a new fetch: those kept so far and those of the fetch before that
    /// are missing from the new one, without what ended more than <see cref="KeptDays"/> days before
    /// <paramref name="today"/>. An offer that left the source while its dates still ran, or without an end date,
    /// ends on <paramref name="lastSeen"/>, the day of the last fetch that had it.
    /// </summary>
    public static List<MatchedOffer> Keep(
        IReadOnlyList<MatchedOffer> before,
        IReadOnlyList<MatchedOffer> past,
        IReadOnlyList<MatchedOffer> now,
        DateOnly lastSeen,
        DateOnly today)
    {
        var current = now.ToHashSet();
        var left = before.Where(offer => !current.Contains(offer))
            .Select(offer => offer with { Deal = offer.Deal with { ValidUntil = RanUntil(offer.Deal.ValidUntil, lastSeen, today) } });
        return
        [
            .. past.Concat(left)
                .Where(offer => offer.Deal.ValidUntil is { } end && today.DayNumber - end.DayNumber <= KeptDays)
                .Distinct(),
        ];
    }

    // Its own end date when that has passed or comes before the last fetch that had it; else that fetch's day.
    private static DateOnly RanUntil(DateOnly? validUntil, DateOnly lastSeen, DateOnly today) =>
        validUntil is { } end && (end < today || end < lastSeen) ? end : lastSeen;
}
