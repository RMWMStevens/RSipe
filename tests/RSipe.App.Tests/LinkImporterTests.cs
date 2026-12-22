using Microsoft.Extensions.Logging;
using RSipe.App.Import;
using RSipe.App.Tests.Support;
using RSipe.Lib.Import;

namespace RSipe.App.Tests;

// The importer runs against a small server on loopback, so these tests allow loopback addresses. The
// tests of the default check use no server at all: they ask for an address inside a network and
// show that nothing was fetched.
public sealed class LinkImporterTests : IAsyncLifetime
{
    private static readonly AddressCheck AllowLoopback = (address, _) => IPAddress.IsLoopback(address) || PublicAddress.IsPublic(address);

    private readonly LogCapture _logs = new();
    private PageServer _server = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _server = await PageServer.StartAsync();

    public async ValueTask DisposeAsync()
    {
        await _server.DisposeAsync();
        _logs.Dispose();
    }

    private LinkImporter Importer(AddressCheck? check = null, TimeSpan? limit = null) =>
        new(check ?? AllowLoopback, LoggerFactory.Create(builder => builder.AddProvider(_logs)).CreateLogger<LinkImporter>())
        {
            TimeLimit = limit ?? TimeSpan.FromSeconds(10),
        };

    [Fact]
    public async Task ImportAsync_ReadsTheRecipe_AsRSipe_WithoutCookies()
    {
        using var importer = Importer();

        var answer = await importer.ImportAsync(_server.BaseAddress + "/cookie", Token);

        Assert.Null(answer.Reason);
        Assert.Equal("Synthetic soup", answer.Recipe!.Name);
        Assert.Equal(4, answer.Recipe.YieldAmount);
        Assert.Equal(30, answer.Recipe.ReadyInMinutes);
        Assert.Equal(_server.BaseAddress + "/cookie", answer.Recipe.SourceLink);
        Assert.Equal("127.0.0.1", answer.Recipe.SourceName);
        Assert.Equal(2, _server.Requests.Count);
        Assert.All(_server.Requests, request => Assert.Contains("| RSipe/1.0 (+https://rsipe.com) | cookie=False", request, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("/meta-latin1")]
    [InlineData("/meta-http-equiv")]
    [InlineData("/meta-utf16")]
    [InlineData("/header-wins")]
    public async Task ImportAsync_CharsetOfTheHeaderOrElseOfTheMetaTag_ReadsThePage(string path)
    {
        using var importer = Importer();

        var answer = await importer.ImportAsync(_server.BaseAddress + path, Token);

        Assert.Equal("Crème brûlée", answer.Recipe!.Name);
    }

    [Fact]
    public async Task ImportAsync_PageInWindows1252_KeepsAccentsQuotesAndDashes()
    {
        using var importer = Importer();

        var answer = await importer.ImportAsync(_server.BaseAddress + "/latin1", Token);

        Assert.Equal("Mum’s crème brûlée – quick", answer.Recipe!.Name);
    }

    [Fact]
    public async Task ImportAsync_PageWithACharsetNetCannotRead_IsReadAsUtf8()
    {
        using var importer = Importer();

        var answer = await importer.ImportAsync(_server.BaseAddress + "/utf7", Token);

        Assert.Equal("Synthetic soup", answer.Recipe!.Name);
    }

    [Fact]
    public async Task ImportAsync_ARedirect_IsFollowed()
    {
        using var importer = Importer();

        var answer = await importer.ImportAsync(_server.BaseAddress + "/redirect", Token);

        Assert.Equal("Synthetic soup", answer.Recipe!.Name);
        Assert.Equal(["/redirect", "/recipe"], _server.Requests.Select(request => request.Split(' ')[0]));
    }

    [Fact]
    public async Task ImportAsync_ARedirectToAPrivateAddress_IsRefusedBeforeAnythingIsSent()
    {
        using var importer = Importer();

        var answer = await importer.ImportAsync(_server.BaseAddress + "/redirect-private", Token);

        Assert.Equal(LinkImportReason.NotAllowed, answer.Reason);
        Assert.Single(_server.Requests);
    }

    [Fact]
    public async Task ImportAsync_ARedirectToAnotherScheme_IsRefused()
    {
        using var importer = Importer();

        Assert.Equal(LinkImportReason.BadLink, (await importer.ImportAsync(_server.BaseAddress + "/redirect-ftp", Token)).Reason);
    }

    [Fact]
    public async Task ImportAsync_MoreThanFiveRedirects_IsUnreachable()
    {
        using var importer = Importer();

        var answer = await importer.ImportAsync(_server.BaseAddress + "/loop", Token);

        Assert.Equal(LinkImportReason.Unreachable, answer.Reason);
        Assert.Equal(LinkImporter.MaxRedirects + 1, _server.Requests.Count);
    }

    [Theory]
    [InlineData("/forbidden", LinkImportReason.Refused)]
    [InlineData("/error", LinkImportReason.Refused)]
    [InlineData("/plain", LinkImportReason.NoRecipe)]
    [InlineData("/big", LinkImportReason.TooBig)]
    [InlineData("/chunked", LinkImportReason.TooBig)]
    [InlineData("/badgzip", LinkImportReason.Unreachable)]
    public async Task ImportAsync_EachProblemHasItsOwnReason(string path, LinkImportReason reason)
    {
        using var importer = Importer();

        var answer = await importer.ImportAsync(_server.BaseAddress + path, Token);

        Assert.Equal(reason, answer.Reason);
        Assert.Null(answer.Recipe);
    }

    [Fact]
    public async Task ImportAsync_APageThatHangs_GivesUpAtTheTimeLimit()
    {
        using var importer = Importer(limit: TimeSpan.FromMilliseconds(500));

        var answer = await importer.ImportAsync(_server.BaseAddress + "/hang", Token);

        Assert.Equal(LinkImportReason.Unreachable, answer.Reason);
    }

    [Fact]
    public async Task ImportAsync_WhenTheCallerCancels_TheCancellationPasses()
    {
        using var importer = Importer();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => importer.ImportAsync(_server.BaseAddress + "/hang", cancelled.Token));
    }

    [Fact]
    public async Task ImportAsync_WithTheDefaultCheck_RefusesTheLoopbackServer_AndNothingReachesIt()
    {
        using var importer = Importer(check: PublicAddress.MayConnect);

        var answer = await importer.ImportAsync(_server.BaseAddress + "/recipe", Token);

        Assert.Equal(LinkImportReason.NotAllowed, answer.Reason);
        Assert.Empty(_server.Requests);
    }

    [Theory]
    [InlineData("http://127.0.0.1/")]
    [InlineData("http://127.0.0.1:9/")]
    [InlineData("http://10.0.0.1/")]
    [InlineData("http://192.168.0.1:8080/admin")]
    [InlineData("http://169.254.169.254/latest/meta-data/")]
    [InlineData("http://[::1]/")]
    [InlineData("http://[::ffff:127.0.0.1]/")]
    [InlineData("https://localhost/")]
    [InlineData("http://2130706433/")]
    // A public address, but not on a web port.
    [InlineData("http://93.184.215.14:22/x")]
    public async Task ImportAsync_AnAddressTheDefaultCheckRefuses_IsNotAllowed(string link)
    {
        using var importer = Importer(check: PublicAddress.MayConnect);

        Assert.Equal(LinkImportReason.NotAllowed, (await importer.ImportAsync(link, Token)).Reason);
    }

    [Fact]
    public async Task ImportAsync_ARedirectToAnotherPort_IsCheckedWithThatPort()
    {
        var server = new Uri(_server.BaseAddress).Port;
        using var importer = Importer(check: (address, port) => IPAddress.IsLoopback(address) && port == server);

        var answer = await importer.ImportAsync(_server.BaseAddress + "/redirect-port", Token);

        Assert.Equal(LinkImportReason.NotAllowed, answer.Reason);
        Assert.Single(_server.Requests);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ftp://example.com/recipe")]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///etc/passwd")]
    [InlineData("not a link")]
    [InlineData("example.com/recipe")]
    public async Task ImportAsync_NotAWebLink_IsBadLink(string? link)
    {
        using var importer = Importer();

        Assert.Equal(LinkImportReason.BadLink, (await importer.ImportAsync(link, Token)).Reason);
        Assert.Empty(_server.Requests);
    }

    [Fact]
    public async Task ImportAsync_ATooLongLink_IsBadLink()
    {
        using var importer = Importer();

        var answer = await importer.ImportAsync("https://example.com/" + new string('a', 500), Token);

        Assert.Equal(LinkImportReason.BadLink, answer.Reason);
    }

    [Fact]
    public async Task ImportAsync_LogsOneEventWithTheHostAndNeverTheAddress()
    {
        using var importer = Importer();

        await importer.ImportAsync(_server.BaseAddress + "/recipe?token=secret", Token);

        var line = Assert.Single(_logs.Lines, line => line.Contains("Import link", StringComparison.Ordinal));
        Assert.Contains("Import link Done for host 127.0.0.1", line, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", line, StringComparison.Ordinal);
        Assert.DoesNotContain("/recipe", line, StringComparison.Ordinal);
        Assert.DoesNotContain("Synthetic soup", line, StringComparison.Ordinal);
    }
}
