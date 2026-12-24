using RSipe.Lib.Offers;

namespace RSipe.App.Tests.Support;

/// <summary>
/// The logo source of an app that no test gave one: a call throws, so a test that fetches a logo without naming a
/// source fails instead of asking the real Wikimedia Commons.
/// </summary>
public sealed class NoNetworkLogoSource : ILogoSource
{
    public Task<LogoAnswer> GetLogoAsync(string fileName, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("This test gave the app no logo source: set AppFactory.LogoSource.");
}
