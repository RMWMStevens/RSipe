using RSipe.Lib.Offers;

namespace RSipe.App.Tests.Support;

/// <summary>
/// An offer source that answers from a table, per chain and page, and counts its calls. A chain and page without
/// an answer gets <see cref="OfferPageAnswer.Failed"/>, so a test that forgets a page sees the chain keep its older
/// offers instead of reaching the network.
/// </summary>
public sealed class FakeOfferSource : IOfferSource
{
    public Dictionary<(string Key, int Page), OfferPageAnswer> Answers { get; } = new();

    public List<(string Key, int Page)> Calls { get; } = [];

    public Task<OfferPageAnswer> GetPageAsync(string chainKey, int page, CancellationToken cancellationToken)
    {
        Calls.Add((chainKey, page));
        return Task.FromResult(Answers.TryGetValue((chainKey, page), out var answer) ? answer : OfferPageAnswer.Failed);
    }

    /// <summary>A page that answers with these rows, and names them as the chain's whole total.</summary>
    public static OfferPageAnswer Page(params OfferProductRow[] rows) => new(OfferPageStatus.Ok, rows, false, null, rows.Length);

    /// <summary>A page that answers with these rows, and says the chain has this many rows in total.</summary>
    public static OfferPageAnswer Page(int total, params OfferProductRow[] rows) => new(OfferPageStatus.Ok, rows, false, null, total);

    /// <summary>A row of the chain, with a lower price and dates around the test clock (2026-12-08).</summary>
    public static OfferProductRow Row(string chainKey, string name, string productId = "p1", decimal price = 1.50m, decimal normal = 2.50m) =>
        new(productId, chainKey, name, null, price, normal, null, null, null, null, "250 g", "groente-fruit", new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 14));

    /// <summary>Answers every chain with one row of its own, so a full run succeeds for all of them.</summary>
    public void AnswerAllChains()
    {
        foreach (var chain in StoreChainList.All)
        {
            Answers[(chain.Key, 1)] = Page(Row(chain.Key, "Courgette"));
        }
    }
}
