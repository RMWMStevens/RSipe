using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RSipe.App.Offers;
using RSipe.App.Tests.Support;
using RSipe.Lib.Offers;

namespace RSipe.App.Tests;

// The logo files: the hash check, the refusal, a 429 that stops the fetch loop, and a restart over kept files.
public sealed class LogoFilesTests : IDisposable
{
    private static readonly byte[] Bytes = "<svg>test</svg>"u8.ToArray();
    private static readonly LogoFiles.Logo Logo = new("jumbo", "Test Logo.svg", Convert.ToHexString(SHA256.HashData(Bytes)), "image/svg+xml");

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"rsipe-test-logos-{Guid.NewGuid():N}");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private LogoFiles Files() => new(_folder, NullLogger<LogoFiles>.Instance, [Logo]);

    private string LogoPath() => Path.Combine(_folder, "jumbo.svg");

    [Fact]
    public void Read_AFileThatMatchesItsHash_IsServed()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllBytes(LogoPath(), Bytes);
        var files = Files();

        var read = files.Read("jumbo");

        Assert.NotNull(read);
        Assert.Equal(Bytes, read.Value.Bytes);
        Assert.Equal("image/svg+xml", read.Value.ContentType);
        Assert.False(files.NeedsFetch("jumbo"));
    }

    [Fact]
    public void Read_AFileThatDoesNotMatchItsHash_CountsAsMissing_AndIsFetchedAgain()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllBytes(LogoPath(), "<svg>changed</svg>"u8.ToArray());
        var files = Files();

        Assert.Null(files.Read("jumbo"));
        Assert.True(files.NeedsFetch("jumbo"));
    }

    [Fact]
    public void Store_BytesThatDoNotMatchTheHash_AreRefused_AndNoFileIsWritten()
    {
        var files = Files();

        files.Store("jumbo", "<svg>changed</svg>"u8.ToArray());

        Assert.Null(files.Read("jumbo"));
        Assert.False(files.NeedsFetch("jumbo"));
        Assert.False(File.Exists(LogoPath()));
    }

    [Fact]
    public void Restart_TheKeptFilesAreAvailable_WithoutAFetch()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllBytes(LogoPath(), Bytes);

        var files = Files();

        Assert.NotNull(files.Read("jumbo"));
        Assert.False(files.NeedsFetch("jumbo"));
    }

    [Fact]
    public async Task Fetch_ADownloadThatMatches_IsKept_AndServed()
    {
        var logos = new FakeLogoSource();
        logos.Answers["Test Logo.svg"] = new LogoAnswer(LogoStatus.Ok, Bytes, null);
        var fetch = Fetch(logos, out var files, out _);

        await fetch.RunOnceAsync(null, Token);

        Assert.Equal(["Test Logo.svg"], logos.Calls);
        Assert.NotNull(files.Read("jumbo"));
        Assert.True(File.Exists(LogoPath()));
    }

    [Fact]
    public async Task Fetch_A429StopsTheLoop_UntilTheWaitCommonsAsksHasPassed()
    {
        var calls = 0;
        var logos = new AnsweringLogoSource(_ =>
        {
            calls++;
            return calls == 1
                ? new LogoAnswer(LogoStatus.RetryLater, null, TimeSpan.FromMinutes(10))
                : new LogoAnswer(LogoStatus.Ok, Bytes, null);
        });
        var fetch = Fetch(logos, out var files, out var clock);

        await fetch.RunOnceAsync(null, Token);

        // The 429 stops the loop: no wait inside the run, and the logo stays missing.
        Assert.Equal(1, calls);
        Assert.True(files.NeedsFetch("jumbo"));

        // A run before the wait has passed fetches nothing; one after it goes on.
        await fetch.RunOnceAsync(null, Token);
        Assert.Equal(1, calls);

        clock.Advance(TimeSpan.FromMinutes(10));
        await fetch.RunOnceAsync(null, Token);
        Assert.Equal(2, calls);
        Assert.NotNull(files.Read("jumbo"));
    }

    [Fact]
    public async Task Fetch_ADownloadThatFails_LeavesTheLogoMissing_ForTheNextRun()
    {
        var fetch = Fetch(new FakeLogoSource(), out var files, out _);

        await fetch.RunOnceAsync(null, Token);

        Assert.Null(files.Read("jumbo"));
        Assert.True(files.NeedsFetch("jumbo"));
    }

    // The fetch service over a test logo list, with every offer chain failing so no catalogue is read.
    private OffersFetchService Fetch(ILogoSource logoSource, out LogoFiles files, out TestClock clock)
    {
        files = Files();
        clock = new TestClock();
        var snapshot = new OfferSnapshot(Path.Combine(_folder, "offers.json"), NullLogger<OfferSnapshot>.Instance);
        var fetch = new OffersFetchService(
            new ServiceCollection().BuildServiceProvider(),
            snapshot,
            files,
            new FakeOfferSource(),
            logoSource,
            Options.Create(new OffersOptions { Enabled = true }),
            clock,
            NullLogger<OffersFetchService>.Instance);
        fetch.RequestDelay = TimeSpan.Zero;
        fetch.LogoInterval = TimeSpan.Zero;
        return fetch;
    }

    private sealed class AnsweringLogoSource(Func<string, LogoAnswer> answer) : ILogoSource
    {
        public Task<LogoAnswer> GetLogoAsync(string fileName, CancellationToken cancellationToken) => Task.FromResult(answer(fileName));
    }
}
