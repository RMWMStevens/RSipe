using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the offers page's markup (docs/features/offers.md). The client has no component tests, so the markup is read
/// as text. How it behaves in a browser is checked on a running app.
/// </summary>
public sealed class OffersPageMarkupTests
{
    private static readonly string Page = File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", "Pages", "OffersPage.razor"));

    [Fact]
    public void TopRowLogo_HasTheStoresNameAsItsText()
    {
        Assert.Contains("<img src=\"@OfferPaths.Logo(chain.Key)\" alt=\"@chain.Name\"", Page, StringComparison.Ordinal);
    }

    [Fact]
    public void ConnectionBack_LoadsAgainOnlyAfterAFailedLoad()
    {
        // A load makes the tiles' choice anew: after a good load that would drop a save's message and leave the tiles.
        Assert.Contains("OnBackAsync() => _outcome is not null and not ApiOutcome.Ok ? LoadAsync() : Task.CompletedTask;", Page, StringComparison.Ordinal);
    }
}
