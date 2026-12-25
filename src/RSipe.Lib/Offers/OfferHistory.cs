namespace RSipe.Lib.Offers;

/// <summary>
/// The offers a chain keeps for days gone by. A meal can be marked as cooked up to 6 days back, with 1 for time
/// zones, and its shopping day lies at most 6 days before that: 13 days together, so 15 leaves 2 to spare.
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
            // Its own end date when that has passed, else the day of the last fetch that had it.
            .Select(offer => offer with { Deal = offer.Deal with { ValidUntil = offer.Deal.ValidUntil is { } end && end < today ? end : lastSeen } });
        return
        [
            .. past.Concat(left)
                .Where(offer => offer.Deal.ValidUntil is { } end && today.DayNumber - end.DayNumber <= KeptDays)
                .Distinct(),
        ];
    }
}
