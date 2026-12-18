using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Hosting;
using RSipe.App.Products;
using RSipe.App.Tests.Support;
using RSipe.DAL;
using RSipe.Lib.Products;

namespace RSipe.App.Tests;

// The shared cooking time of a box: any member sets or changes it, every member sees the newest, and the row holds no member.
public sealed class ProductTimeApiTests : ProductApiBase
{
    [Fact]
    public async Task Put_SetsTheTimeForEveryMember_AndTheNewestWriteWins()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await SetTimeAsync(_author, FakeProductSource.Rice, 10)).StatusCode);
        Assert.Equal(10, (await ReadProductAsync(_other, FakeProductSource.Rice)).CookingMinutes);

        Assert.Equal(HttpStatusCode.NoContent, (await SetTimeAsync(_other, FakeProductSource.Rice, 12)).StatusCode);

        Assert.Equal(12, (await ReadProductAsync(_author, FakeProductSource.Rice)).CookingMinutes);
        Assert.Equal(1, await _app.WithDatabaseAsync(database => database.ProductTimes.CountAsync(Token)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(600)]
    public async Task Put_TheLimits_AreAccepted(int minutes)
    {
        Assert.Equal(HttpStatusCode.NoContent, (await SetTimeAsync(_author, FakeProductSource.Rice, minutes)).StatusCode);

        Assert.Equal(minutes, (await ReadProductAsync(_author, FakeProductSource.Rice)).CookingMinutes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(601)]
    public async Task Put_OutsideOneToSixHundred_Is400_AndKeepsTheOldTime(int minutes)
    {
        await SetTimeAsync(_author, FakeProductSource.Rice, 10);

        var response = await SetTimeAsync(_author, FakeProductSource.Rice, minutes);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(10, (await ReadProductAsync(_author, FakeProductSource.Rice)).CookingMinutes);
    }

    [Fact]
    public async Task Put_NameForAnUnknownBox_IsKept_AndATimeChangeWithoutANameKeepsIt()
    {
        await SetTimeAsync(_author, FakeProductSource.Unknown, 8, "  Corner shop rice ");
        await SetTimeAsync(_other, FakeProductSource.Unknown, 9);

        var product = await ReadProductAsync(_author, FakeProductSource.Unknown);

        Assert.Equal((9, "Corner shop rice"), (product.CookingMinutes, product.StoredName));
    }

    [Theory]
    [InlineData("a\nb")]
    public async Task Put_NameWithALineBreak_Is400(string name) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await SetTimeAsync(_author, FakeProductSource.Unknown, 8, name)).StatusCode);

    [Theory]
    [InlineData("Rice, see bit.ly/abc")]
    [InlineData("oma@example.com")]
    [InlineData("Bel 0612345678")]
    public async Task Put_NameWithContactDetails_Is400_AndNothingIsStored(string name)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await SetTimeAsync(_author, FakeProductSource.Unknown, 8, name)).StatusCode);

        Assert.Null((await ReadProductAsync(_author, FakeProductSource.Unknown)).StoredName);
    }

    [Fact]
    public async Task Put_NameWithInvisibleCharacters_IsStoredWithoutThem()
    {
        await SetTimeAsync(_author, FakeProductSource.Unknown, 8, "Shop" + (char)0x200B + " rice");

        Assert.Equal("Shop rice", (await ReadProductAsync(_author, FakeProductSource.Unknown)).StoredName);
    }

    [Fact]
    public async Task Put_TooLongName_Is400() =>
        Assert.Equal(HttpStatusCode.BadRequest, (await SetTimeAsync(_author, FakeProductSource.Unknown, 8, new string('x', ProductRules.NameMax + 1))).StatusCode);

    [Fact]
    public async Task Put_BadBarcode_Is400_BodyThatIsNotMinutes_Is400_NotJson_Is415()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await SetTimeAsync(_author, "5412345678901", 10)).StatusCode);

        var notMinutes = await _author.PutAsync(new Uri(ProductPaths.CookingTime(FakeProductSource.Rice), UriKind.Relative), Text("[1]"), Token);
        var form = await _author.PutAsync(new Uri(ProductPaths.CookingTime(FakeProductSource.Rice), UriKind.Relative), Text("minutes=10", "application/x-www-form-urlencoded"), Token);

        Assert.Equal(HttpStatusCode.BadRequest, notMinutes.StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, form.StatusCode);
    }

    [Fact]
    public async Task Put_SignedOut_Is401()
    {
        var response = await _app.CreateClient().PutAsync(
            new Uri(ProductPaths.CookingTime(FakeProductSource.Rice), UriKind.Relative), Text("{\"minutes\":10}"), Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Put_OverTheHourlyLimit_Is429()
    {
        for (var call = 0; call < ProductOrchestrator.TimeChangesPerHour; call++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await SetTimeAsync(_author, FakeProductSource.Rice, 5 + call % 10)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await SetTimeAsync(_author, FakeProductSource.Rice, 5)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SetTimeAsync(_other, FakeProductSource.Rice, 5)).StatusCode);
    }

    [Fact]
    public async Task SetTime_TwoMembersSaveTheFirstTimeTogether_BothSucceed_AndTheBoxKeepsOneRow()
    {
        // Each call finds no row, then waits before its save until the other has found none too: both then add a row, and the
        // unique index refuses one of them.
        using var bothFoundNoRow = new Barrier(2);
        var wait = new BeforeSave(() =>
        {
            if (!bothFoundNoRow.SignalAndWait(Limit))
                throw new TimeoutException("The other call never reached its save.");
        });
        await using var firstContext = _app.NewContext(wait);
        await using var secondContext = _app.NewContext(wait);

        // Task.Run: the interceptor blocks the thread of a call until the other call arrives.
        var results = await Task.WhenAll(
            Task.Run(() => SetTimeAsync(firstContext, 1, 10), Token),
            Task.Run(() => SetTimeAsync(secondContext, 2, 12), Token));

        Assert.All(results, result => Assert.Equal(ProductOutcome.Ok, result.Outcome));
        var rows = await _app.WithDatabaseAsync(database => database.ProductTimes.ToArrayAsync(Token));
        Assert.Contains(Assert.Single(rows).CookingMinutes, new[] { 10, 12 });
    }

    [Fact]
    public async Task TheTable_HoldsNoMemberAndNoDataOfTheSource()
    {
        await SetTimeAsync(_author, FakeProductSource.Rice, 10);

        var columns = await _app.WithDatabaseAsync(database =>
            database.Database.SqlQueryRaw<string>("SELECT name AS \"Value\" FROM pragma_table_info('ProductTimes')").ToListAsync(Token));

        Assert.Equal(["Barcode", "CookingMinutes", "Id", "Name", "UpdatedAt"], columns.Order());
    }

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private static Task<ProductResult> SetTimeAsync(RSipeDbContext database, int member, int minutes)
    {
        var limits = new RequestLimits(TimeProvider.System);
        var lookups = new ProductLookups(new FakeProductSource(), new ProductCache(TimeProvider.System), limits, NullLogger<ProductLookups>.Instance);
        return new ProductOrchestrator(database, lookups, limits, TimeProvider.System)
            .SetTimeAsync(FakeProductSource.Rice, new ProductTimeSave(minutes, null), member, Token);
    }
}
