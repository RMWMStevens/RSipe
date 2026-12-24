using RSipe.Lib.Offers;

namespace RSipe.Lib.Tests.Offers;

public sealed class OfferHistoryTests
{
    private static readonly DateOnly Today = new(2026, 12, 23);
    private static readonly DateOnly LastSeen = new(2026, 12, 22);

    private static MatchedOffer Offer(string product, DateOnly? until) =>
        new(1, new OfferDeal("jumbo", product, product, 1m, 2m, null, null, null, null, null, new DateOnly(2026, 12, 1), until));

    [Fact]
    public void Keep_AnOfferStillThere_IsNotPast()
    {
        var offer = Offer("p1", Today.AddDays(3));

        Assert.Empty(OfferHistory.Keep([offer], [], [offer], LastSeen, Today));
    }

    [Fact]
    public void Keep_AnOfferThatLeft_EndsWhenItWasLastSeen_UnlessItEndedBefore()
    {
        var past = OfferHistory.Keep(
            [Offer("running", Today.AddDays(3)), Offer("open", null), Offer("ended", LastSeen.AddDays(-2))], [], [], LastSeen, Today);

        Assert.Equal(
            [("running", LastSeen), ("open", LastSeen), ("ended", LastSeen.AddDays(-2))],
            past.Select(offer => (offer.Deal.ProductId, offer.Deal.ValidUntil!.Value)));
    }

    [Fact]
    public void Keep_DropsWhatEndedMoreThanKeptDaysAgo()
    {
        var kept = Offer("kept", Today.AddDays(-OfferHistory.KeptDays));
        var dropped = Offer("dropped", Today.AddDays(-OfferHistory.KeptDays - 1));

        Assert.Equal([kept], OfferHistory.Keep([], [kept, dropped], [], LastSeen, Today));
    }
}
