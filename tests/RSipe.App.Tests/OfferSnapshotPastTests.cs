using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Offers;
using RSipe.Lib.Offers;

namespace RSipe.App.Tests;

// The past offers in the snapshot file (docs/features/statistics.md).
public sealed class OfferSnapshotPastTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"rsipe-test-offers-{Guid.NewGuid():N}");

    private string FilePath => Path.Combine(_folder, "offers.json");

    private OfferSnapshot Open() => new(FilePath, NullLogger<OfferSnapshot>.Instance);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    // As the release before writes it: version 1, without "past".
    [Fact]
    public void AFileWithoutPast_Reads_AndAReplaceKeepsWhatLeft()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, """
            {"version":1,"chains":[{"key":"jumbo","fetchedAt":"2026-12-08T05:00:00Z","down":false,"offers":[
              {"ingredientId":1,"deal":{"chainKey":"jumbo","productId":"p1","productName":"Courgette","price":1.5,"normalPrice":2.5,
               "validFrom":"2026-12-07","validUntil":"2026-12-14"}}]}]}
            """);
        var snapshot = Open();
        var old = snapshot.Chain("jumbo")!;
        Assert.Null(old.Past);
        Assert.Single(old.Offers);

        snapshot.Replace(new ChainSnapshot("jumbo", new DateTime(2026, 12, 9, 5, 0, 0, DateTimeKind.Utc), Down: false, []));

        var past = Assert.Single(Open().Chain("jumbo")!.Past!);
        Assert.Equal(new DateOnly(2026, 12, 8), past.Deal.ValidUntil);
        // The version stays, so the release before still reads the file.
        Assert.StartsWith("{\"version\":1,", File.ReadAllText(FilePath), StringComparison.Ordinal);
    }
}
