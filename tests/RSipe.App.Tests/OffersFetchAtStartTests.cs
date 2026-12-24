using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RSipe.App.Offers;
using RSipe.App.Tests.Support;
using RSipe.Lib.Offers;

namespace RSipe.App.Tests;

// The fetch at a start (Offers:FetchAtStart): it waits a minute, then fetches what is missing, and sends
// nothing over a fresh copy. The folder is filled through a first app's own start, as a restart test does.
public sealed class OffersFetchAtStartTests : IAsyncLifetime
{
    private static readonly byte[] LogoBytes = "RSipe test logo"u8.ToArray();

    // The chains of the app's own logo list, with the hash of the test's own bytes, so a stored file verifies.
    private static IReadOnlyList<LogoFiles.Logo> TestLogos { get; } =
        [.. LogoFiles.All.Select(logo => new LogoFiles.Logo(logo.ChainKey, logo.ChainKey + ".png", Convert.ToHexString(SHA256.HashData(LogoBytes)), "image/png"))];

    private FakeOfferSource _source = null!;
    private FakeLogoSource _logoSource = null!;
    private AppFactory _app = null!;
    private OffersFetchService _fetch = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _source = new FakeOfferSource();
        _logoSource = new FakeLogoSource();
        _app = new AppFactory
        {
            LoginEnabled = true,
            OfferSource = _source,
            LogoSource = _logoSource,
            Settings = new Dictionary<string, string?> { ["Offers:Enabled"] = "true", ["Offers:FetchAtStart"] = "true" },
        };
        await _app.MigrateDatabaseAsync(Token);
        _fetch = _app.Services.GetRequiredService<OffersFetchService>();
        _fetch.RequestDelay = TimeSpan.Zero;
        _fetch.LogoInterval = TimeSpan.Zero;
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task StartAsync_NoSavedCopy_FetchesEveryChainAndTheMissingLogos()
    {
        AnswerAllChains(_source);

        await _fetch.StartAsync(Token);
        try
        {
            await WaitForAsync(() => _app.Clock.PendingTimers == 1, "the startup wait");
            Assert.Empty(_source.Calls);
            _app.Clock.Advance(TimeSpan.FromMinutes(1));
            await WaitForAsync(() => _app.Clock.PendingTimers == 1, "the startup run");

            Assert.Equal(16, _source.Calls.Select(call => call.Key).Distinct().Count());
            Assert.Equal(LogosCount, _logoSource.Calls.Count);
            // One Information line with both counts, and no error.
            var line = Assert.Single(_app.Logs.Lines, line => line.StartsWith("Information", StringComparison.Ordinal) && line.Contains("startup fetch", StringComparison.Ordinal));
            Assert.Contains("16 chains and 14 logos", line, StringComparison.Ordinal);
            Assert.DoesNotContain(_app.Logs.Lines, line => line.StartsWith("Error", StringComparison.Ordinal));
        }
        finally
        {
            await _fetch.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task StartAsync_SomeChainsFresh_FetchesOnlyTheOthers()
    {
        var folder = NewFolder();
        AppFactory? first = null;
        AppFactory? second = null;
        try
        {
            first = await FirstStartAsync(folder, storeLogos: true);
            // Jumbo and Aldi are fetched again a day later, so only they are fresh at the second start.
            first.Clock.Advance(TimeSpan.FromHours(25));
            await first.Services.GetRequiredService<OffersFetchService>().RunOnceAsync(new[] { "jumbo", "aldi" }, Token);

            var next = await SecondAppAsync(folder);
            second = next.App;
            var source = next.Source;
            var logoSource = next.Logos;
            second.Clock.Advance(TimeSpan.FromHours(25));
            var fetch = second.Services.GetRequiredService<OffersFetchService>();
            await fetch.StartAsync(Token);
            try
            {
                await WaitForAsync(() => second.Clock.PendingTimers == 1, "the startup wait");
                second.Clock.Advance(TimeSpan.FromMinutes(1));
                await WaitForAsync(() => second.Clock.PendingTimers == 1, "the startup run");

                var asked = source.Calls.Select(call => call.Key).Distinct().ToList();
                Assert.Equal(14, asked.Count);
                Assert.DoesNotContain("jumbo", asked);
                Assert.DoesNotContain("aldi", asked);
                Assert.Empty(logoSource.Calls);
                var line = Assert.Single(second.Logs.Lines, line => line.StartsWith("Information", StringComparison.Ordinal) && line.Contains("startup fetch", StringComparison.Ordinal));
                Assert.Contains("14 chains and 0 logos", line, StringComparison.Ordinal);
            }
            finally
            {
                await fetch.StopAsync(CancellationToken.None);
            }
        }
        finally
        {
            await DisposeAppsAsync(folder, second, first);
        }
    }

    [Fact]
    public async Task StartAsync_AllChainsFreshAndLogosMissing_FetchesOnlyTheLogos()
    {
        var folder = NewFolder();
        AppFactory? first = null;
        AppFactory? second = null;
        try
        {
            first = await FirstStartAsync(folder, storeLogos: false);
            var next = await SecondAppAsync(folder);
            second = next.App;
            var source = next.Source;
            var logoSource = next.Logos;
            var fetch = second.Services.GetRequiredService<OffersFetchService>();
            await fetch.StartAsync(Token);
            try
            {
                await WaitForAsync(() => second.Clock.PendingTimers == 1, "the startup wait");
                second.Clock.Advance(TimeSpan.FromMinutes(1));
                await WaitForAsync(() => second.Clock.PendingTimers == 1, "the startup run");

                Assert.Empty(source.Calls);
                Assert.Equal(LogosCount, logoSource.Calls.Count);
                var line = Assert.Single(second.Logs.Lines, line => line.StartsWith("Information", StringComparison.Ordinal) && line.Contains("startup fetch", StringComparison.Ordinal));
                Assert.Contains("0 chains and 14 logos", line, StringComparison.Ordinal);
            }
            finally
            {
                await fetch.StopAsync(CancellationToken.None);
            }
        }
        finally
        {
            await DisposeAppsAsync(folder, second, first);
        }
    }

    [Fact]
    public async Task StartAsync_AllFreshAndLogosThere_SendsNoRequest()
    {
        var folder = NewFolder();
        AppFactory? first = null;
        AppFactory? second = null;
        try
        {
            first = await FirstStartAsync(folder, storeLogos: true);
            var next = await SecondAppAsync(folder);
            second = next.App;
            var source = next.Source;
            var logoSource = next.Logos;
            var fetch = second.Services.GetRequiredService<OffersFetchService>();
            await fetch.StartAsync(Token);
            try
            {
                await WaitForAsync(() => second.Clock.PendingTimers == 1, "the startup wait");
                second.Clock.Advance(TimeSpan.FromMinutes(1));
                // The decision runs and finds nothing missing; the loop then waits for the scheduled time.
                await WaitForAsync(() => second.Clock.PendingTimers == 1, "the decision and the scheduled wait");

                Assert.Empty(source.Calls);
                Assert.Empty(logoSource.Calls);
                Assert.DoesNotContain(second.Logs.Lines, line => line.Contains("startup fetch", StringComparison.Ordinal));
            }
            finally
            {
                await fetch.StopAsync(CancellationToken.None);
            }
        }
        finally
        {
            await DisposeAppsAsync(folder, second, first);
        }
    }

    [Fact]
    public async Task StartAsync_EnabledOff_FetchesNothing()
    {
        await using var app = new AppFactory
        {
            LoginEnabled = true,
            OfferSource = _source,
            LogoSource = _logoSource,
            Settings = new Dictionary<string, string?> { ["Offers:Enabled"] = "false", ["Offers:FetchAtStart"] = "true" },
        };
        await app.MigrateDatabaseAsync(Token);
        var fetch = app.Services.GetRequiredService<OffersFetchService>();

        // StartAsync runs ExecuteAsync on a thread pool thread, so wait for its line before asserting.
        await fetch.StartAsync(Token);
        await WaitForAsync(() => app.Logs.Lines.Any(line => line.Contains("offers are off", StringComparison.Ordinal)), "the off line");
        app.Clock.Advance(TimeSpan.FromHours(26));

        Assert.Empty(_source.Calls);
        Assert.Empty(_logoSource.Calls);
        Assert.Contains(app.Logs.Lines, line => line.StartsWith("Information", StringComparison.Ordinal) && line.Contains("offers are off", StringComparison.Ordinal));
    }

    [Fact]
    public async Task StartAsync_WaitsAMinuteBeforeFetching()
    {
        AnswerAllChains(_source);

        await _fetch.StartAsync(Token);
        try
        {
            await WaitForAsync(() => _app.Clock.PendingTimers == 1, "the startup wait");
            _app.Clock.Advance(TimeSpan.FromSeconds(59));
            Assert.Empty(_source.Calls);
            _app.Clock.Advance(TimeSpan.FromSeconds(1));
            await WaitForAsync(() => _source.Calls.Count == 16, "the startup run at 60 seconds");
        }
        finally
        {
            await _fetch.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task StartAsync_StoppedWithinTheMinute_SendsNothing()
    {
        AnswerAllChains(_source);

        await _fetch.StartAsync(Token);
        await WaitForAsync(() => _app.Clock.PendingTimers == 1, "the startup wait");
        await _fetch.StopAsync(CancellationToken.None);

        _app.Clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Empty(_source.Calls);
        Assert.Empty(_logoSource.Calls);
    }

    [Fact]
    public async Task StartAsync_ScheduledTimePassesDuringTheWait_StillRunsTheScheduledRun()
    {
        var folder = NewFolder();
        AppFactory? first = null;
        AppFactory? second = null;
        try
        {
            first = await FirstStartAsync(folder, storeLogos: true);
            var next = await SecondAppAsync(folder);
            second = next.App;
            var source = next.Source;
            var logoSource = next.Logos;
            // 30 seconds before the 18:00 Amsterdam run (17:00 UTC in December); the copy is still fresh.
            second.Clock.Advance(TimeSpan.FromHours(7) + TimeSpan.FromMinutes(59) + TimeSpan.FromSeconds(30));
            var fetch = second.Services.GetRequiredService<OffersFetchService>();
            await fetch.StartAsync(Token);
            try
            {
                await WaitForAsync(() => second.Clock.PendingTimers == 1, "the startup wait");
                // The startup minute ends 30 seconds after the scheduled time; the scheduled run follows at once.
                second.Clock.Advance(TimeSpan.FromMinutes(1));
                await WaitForAsync(() => source.Calls.Count == 16, "the scheduled run");

                Assert.Equal(16, source.Calls.Select(call => call.Key).Distinct().Count());
                Assert.Empty(logoSource.Calls);
                Assert.DoesNotContain(second.Logs.Lines, line => line.Contains("startup fetch", StringComparison.Ordinal));
            }
            finally
            {
                await fetch.StopAsync(CancellationToken.None);
            }
        }
        finally
        {
            await DisposeAppsAsync(folder, second, first);
        }
    }

    [Fact]
    public async Task StartAsync_OldCopyAndAGoodSource_LogsNoError()
    {
        var folder = NewFolder();
        AppFactory? first = null;
        AppFactory? second = null;
        try
        {
            first = await FirstStartAsync(folder, storeLogos: true);
            var next = await SecondAppAsync(folder);
            second = next.App;
            var source = next.Source;
            second.Clock.Advance(TimeSpan.FromHours(25));
            var fetch = second.Services.GetRequiredService<OffersFetchService>();
            await fetch.StartAsync(Token);
            try
            {
                await WaitForAsync(() => second.Clock.PendingTimers == 1, "the startup wait");
                Assert.Equal(0, OutageErrors(second));
                second.Clock.Advance(TimeSpan.FromMinutes(1));
                await WaitForAsync(() => second.Clock.PendingTimers == 1, "the startup run");

                Assert.Equal(16, source.Calls.Select(call => call.Key).Distinct().Count());
                Assert.Equal(0, OutageErrors(second));
            }
            finally
            {
                await fetch.StopAsync(CancellationToken.None);
            }
        }
        finally
        {
            await DisposeAppsAsync(folder, second, first);
        }
    }

    [Fact]
    public async Task StartAsync_OldCopyAndAFailingSource_OneErrorPerChainOverRestarts()
    {
        var folder = NewFolder();
        AppFactory? first = null;
        AppFactory? second = null;
        AppFactory? third = null;
        try
        {
            first = await FirstStartAsync(folder, storeLogos: true);

            second = (await SecondAppAsync(folder, answerChains: false)).App;
            second.Clock.Advance(TimeSpan.FromHours(25));
            var fetch = second.Services.GetRequiredService<OffersFetchService>();
            await fetch.StartAsync(Token);
            await WaitForAsync(() => second.Clock.PendingTimers == 1, "the startup wait");
            Assert.Equal(0, OutageErrors(second));
            second.Clock.Advance(TimeSpan.FromMinutes(1));
            // The run fails every chain: one error each, then the retry wait.
            await WaitForAsync(() => OutageErrors(second) == 16 && second.Clock.PendingTimers == 1, "the failed startup run");
            Assert.Equal(16, OutageErrors(second));
            await fetch.StopAsync(CancellationToken.None);

            // A restart over the same folder: the down flag in the file keeps the same outage from logging again.
            third = (await SecondAppAsync(folder, answerChains: false)).App;
            third.Clock.Advance(TimeSpan.FromHours(25));
            var thirdFetch = third.Services.GetRequiredService<OffersFetchService>();
            await thirdFetch.StartAsync(Token);
            await WaitForAsync(() => third.Clock.PendingTimers == 1, "the startup wait");
            Assert.Equal(0, OutageErrors(third));
            third.Clock.Advance(TimeSpan.FromMinutes(1));
            await WaitForAsync(() => third.Logs.Lines.Any(line => line.Contains("startup fetch", StringComparison.Ordinal)) && third.Clock.PendingTimers == 1, "the failed startup run");
            Assert.Equal(0, OutageErrors(third));
            await thirdFetch.StopAsync(CancellationToken.None);
        }
        finally
        {
            await DisposeAppsAsync(folder, third, second, first);
        }
    }

    [Fact]
    public async Task StartAsync_TheStartupRunKeepsTheRequestPace()
    {
        _fetch.RequestDelay = TimeSpan.FromMinutes(1);
        AnswerAllChains(_source);

        await _fetch.StartAsync(Token);
        try
        {
            await WaitForAsync(() => _app.Clock.PendingTimers == 1, "the startup wait");
            _app.Clock.Advance(TimeSpan.FromMinutes(1));
            await WaitForAsync(() => _source.Calls.Count == 1, "the first request");
            await WaitForAsync(() => _app.Clock.PendingTimers == 1, "the wait between requests");
            _app.Clock.Advance(TimeSpan.FromMinutes(1));
            await WaitForAsync(() => _source.Calls.Count == 2, "the second request");
            _app.Clock.Advance(TimeSpan.FromMinutes(1));
            await WaitForAsync(() => _source.Calls.Count == 3, "the third request");
        }
        finally
        {
            await _fetch.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public void FetchAtStart_OffByDefaultInCode() => Assert.False(new OffersOptions().FetchAtStart);

    [Fact]
    public async Task FetchAtStart_OffOutsideProduction()
    {
        await using var testing = new AppFactory();
        Assert.False(testing.Services.GetRequiredService<IOptions<OffersOptions>>().Value.FetchAtStart);

        // Development switches the login on with an admin email, so the host's admin sync reads the Users
        // table at start: migrate first, as a real start does.
        await using var development = new AppFactory { EnvironmentName = "Development" };
        await development.MigrateDatabaseAsync(Token);
        var offers = development.Services.GetRequiredService<IOptions<OffersOptions>>().Value;
        Assert.True(offers.Enabled);
        Assert.False(offers.FetchAtStart);
    }

    [Fact]
    public async Task FetchAtStart_OnInProduction()
    {
        await using var production = new AppFactory { EnvironmentName = "Production", Settings = AppFactory.ProductionMailSettings };
        var offers = production.Services.GetRequiredService<IOptions<OffersOptions>>().Value;
        Assert.True(offers.Enabled);
        Assert.True(offers.FetchAtStart);
    }

    private static int LogosCount => LogoFiles.All.Length;

    private static string NewFolder() => Path.Combine(Path.GetTempPath(), $"rsipe-test-start-{Guid.NewGuid():N}");

    private static void AnswerAllChains(FakeOfferSource source)
    {
        foreach (var chain in StoreChainList.All)
        {
            source.Answers[(chain.Key, 1)] = FakeOfferSource.Page(FakeOfferSource.Row(chain.Key, "Courgette"));
        }
    }

    private static void AnswerAllLogos(FakeLogoSource source)
    {
        foreach (var logo in TestLogos)
        {
            source.Answers[logo.FileName] = new LogoAnswer(LogoStatus.Ok, LogoBytes, null);
        }
    }

    private static int OutageErrors(AppFactory app) =>
        app.Logs.Lines.Count(line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains("offers of", StringComparison.Ordinal));

    // A first start over an empty folder, which fetches every chain and, when storeLogos, every logo. The app
    // stays alive (its folder is shared with the next app), so the caller disposes it.
    private static async Task<AppFactory> FirstStartAsync(string folder, bool storeLogos)
    {
        var source = new FakeOfferSource();
        var logos = new FakeLogoSource();
        AnswerAllChains(source);
        if (storeLogos)
        {
            AnswerAllLogos(logos);
        }

        var app = new AppFactory
        {
            LoginEnabled = true,
            OffersFolder = folder,
            OfferLogos = TestLogos,
            OfferSource = source,
            LogoSource = logos,
            Settings = new Dictionary<string, string?> { ["Offers:Enabled"] = "true", ["Offers:FetchAtStart"] = "true" },
        };
        await app.MigrateDatabaseAsync(Token);
        var fetch = app.Services.GetRequiredService<OffersFetchService>();
        fetch.RequestDelay = TimeSpan.Zero;
        fetch.LogoInterval = TimeSpan.Zero;
        await fetch.StartAsync(Token);
        await WaitForAsync(() => app.Clock.PendingTimers == 1, "the startup wait");
        app.Clock.Advance(TimeSpan.FromMinutes(1));
        await WaitForAsync(() => app.Clock.PendingTimers == 1, "the startup run");
        await fetch.StopAsync(CancellationToken.None);
        return app;
    }

    // A next app over a filled folder, with the startup fetch on and fresh fakes that answer every chain.
    private static async Task<(AppFactory App, FakeOfferSource Source, FakeLogoSource Logos)> SecondAppAsync(string folder, bool answerChains = true)
    {
        var source = new FakeOfferSource();
        var logoSource = new FakeLogoSource();
        if (answerChains)
        {
            AnswerAllChains(source);
        }

        var app = new AppFactory
        {
            LoginEnabled = true,
            OffersFolder = folder,
            OfferLogos = TestLogos,
            OfferSource = source,
            LogoSource = logoSource,
            Settings = new Dictionary<string, string?> { ["Offers:Enabled"] = "true", ["Offers:FetchAtStart"] = "true" },
        };
        await app.MigrateDatabaseAsync(Token);
        var fetch = app.Services.GetRequiredService<OffersFetchService>();
        fetch.RequestDelay = TimeSpan.Zero;
        fetch.LogoInterval = TimeSpan.Zero;
        return (app, source, logoSource);
    }

    // The apps share the folder, and each factory deletes its offers folder when disposed: the last one first.
    private static async Task DisposeAppsAsync(string folder, params AppFactory?[] apps)
    {
        foreach (var app in apps)
        {
            if (app is not null)
            {
                await app.DisposeAsync();
            }
        }

        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // Waits until the condition holds, polling in real time; the code under test runs on the test clock.
    private static async Task WaitForAsync(Func<bool> condition, string what)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }
}
