using RSipe.Lib.Offers;

namespace RSipe.App.Tests.Support;

/// <summary>
/// The offer source of an app that no test gave one: a call throws, so a test that fetches without naming a
/// <see cref="FakeOfferSource"/> fails instead of asking the real PrijsProfeet.
/// </summary>
public sealed class NoNetworkOfferSource : IOfferSource
{
    public Task<OfferPageAnswer> GetPageAsync(string chainKey, int page, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("This test gave the app no offer source: set AppFactory.OfferSource.");
}
