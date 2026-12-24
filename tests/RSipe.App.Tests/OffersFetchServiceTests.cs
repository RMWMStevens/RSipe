using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RSipe.App.Offers;
using RSipe.App.Tests.Support;
using RSipe.Lib.Offers;

namespace RSipe.App.Tests;

// The offer fetch: the schedule, the per-chain validation, the outage log, the retry, and the snapshot file.
public sealed class OffersFetchServiceTests : IAsyncLifetime
{
    private FakeOfferSource _source = null!;
    private FakeLogoSource _logos = null!;
    private AppFactory _app = null!;
    private OffersFetchService _fetch = null!;
    private (TimeSpan Request, TimeSpan Logo, TimeSpan Retry) _defaults;
    private readonly List<string> _manualFolders = [];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _source = new FakeOfferSource();
        _logos = new FakeLogoSource();
        _app = new AppFactory
        {
            LoginEnabled = true,
            OfferSource = _source,
            LogoSource = _logos,
            Settings = new Dictionary<string, string?> { ["Offers:Enabled"] = "true" },
        };
        await _app.MigrateDatabaseAsync(Token);
        _fetch = _app.Services.GetRequiredService<OffersFetchService>();
        _defaults = (_fetch.RequestDelay, _fetch.LogoInterval, _fetch.RetryDelay);
        _fetch.RequestDelay = TimeSpan.Zero;
        _fetch.LogoInterval = TimeSpan.Zero;
        _fetch.RetryDelay = TimeSpan.Zero;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        foreach (var folder in _manualFolders.Where(Directory.Exists))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void NextRun_IsTheNextSixOrEighteenAmsterdam()
    {
        // Amsterdam is UTC+1 in December and UTC+2 in July.
        Assert.Equal(new DateTimeOffset(2026, 12, 8, 5, 0, 0, TimeSpan.Zero), _fetch.NextRun(new DateTimeOffset(2026, 12, 8, 4, 0, 0, TimeSpan.Zero)));
        Assert.Equal(new DateTimeOffset(2026, 12, 8, 17, 0, 0, TimeSpan.Zero), _fetch.NextRun(new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero)));
        Assert.Equal(new DateTimeOffset(2026, 12, 9, 5, 0, 0, TimeSpan.Zero), _fetch.NextRun(new DateTimeOffset(2026, 12, 8, 17, 30, 0, TimeSpan.Zero)));
        Assert.Equal(new DateTimeOffset(2026, 7, 1, 16, 0, 0, TimeSpan.Zero), _fetch.NextRun(new DateTimeOffset(2026, 7, 1, 4, 30, 0, TimeSpan.Zero)));
        Assert.Equal(new DateTimeOffset(2026, 7, 1, 16, 0, 0, TimeSpan.Zero), _fetch.NextRun(new DateTimeOffset(2026, 7, 1, 15, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void TheDelaysKeepTheSourceUnderItsLimit()
    {
        Assert.Equal(TimeSpan.FromMilliseconds(2100), _defaults.Request);
        Assert.Equal(TimeSpan.FromMinutes(1), _defaults.Logo);
        Assert.Equal(TimeSpan.FromMinutes(30), _defaults.Retry);
    }

    [Fact]
    public async Task Run_FetchesEveryChain_AndKeepsTheMatchedOffers()
    {
        AnswerAllChainsWithOffers();

        var failed = await _fetch.RunOnceAsync(null, Token);

        Assert.Empty(failed);
        Assert.Equal(16, _source.Calls.Select(call => call.Key).Distinct().Count());
        var snapshot = _app.Services.GetRequiredService<OfferSnapshot>();
        var jumbo = snapshot.Chain("jumbo");
        Assert.NotNull(jumbo);
        Assert.False(jumbo.Down);
        var offer = Assert.Single(jumbo.Offers);
        Assert.Equal("Courgette", offer.Deal.ProductName);
        Assert.Equal(1.50m, offer.Deal.Price);
        Assert.Equal(2.50m, offer.Deal.NormalPrice);
        Assert.Equal(250m, offer.Deal.PackAmount);
        Assert.Equal(OfferPackUnit.Gram, offer.Deal.PackUnit);
    }

    [Fact]
    public async Task Run_AnIgnoredFilter_KeepsTheChainsOlderOffers()
    {
        AnswerAllChainsWithOffers();
        await _fetch.RunOnceAsync(null, Token);
        var snapshot = _app.Services.GetRequiredService<OfferSnapshot>();
        var before = snapshot.Chain("jumbo")!;
        _app.Clock.Advance(TimeSpan.FromHours(1));

        _source.Answers[("jumbo", 1)] = new OfferPageAnswer(OfferPageStatus.Ok, [FakeOfferSource.Row("jumbo", "Courgette", "p2")], FilterIgnored: true, null, 1);
        var failed = await _fetch.RunOnceAsync(["jumbo"], Token);

        Assert.Equal(["jumbo"], failed);
        var after = snapshot.Chain("jumbo")!;
        Assert.Equal(before.FetchedAt, after.FetchedAt);
        Assert.Equal("p1", Assert.Single(after.Offers).Deal.ProductId);
    }

    [Fact]
    public async Task Run_ARowOfAnotherChain_KeepsTheChainsOlderOffers()
    {
        AnswerAllChainsWithOffers();
        await _fetch.RunOnceAsync(null, Token);
        var snapshot = _app.Services.GetRequiredService<OfferSnapshot>();
        var before = snapshot.Chain("jumbo")!;

        _source.Answers[("jumbo", 1)] = FakeOfferSource.Page(FakeOfferSource.Row("aldi", "Courgette", "p2"));
        var failed = await _fetch.RunOnceAsync(["jumbo"], Token);

        Assert.Equal(["jumbo"], failed);
        Assert.Equal(before.FetchedAt, snapshot.Chain("jumbo")!.FetchedAt);
    }

    [Fact]
    public async Task Run_AnEmptyAnswer_KeepsTheChainsOlderOffers()
    {
        AnswerAllChainsWithOffers();
        await _fetch.RunOnceAsync(null, Token);
        var snapshot = _app.Services.GetRequiredService<OfferSnapshot>();
        var before = snapshot.Chain("jumbo")!;

        // The source answers no rows at all: never a good fetch, so the chain keeps its older offers, counts as
        // failed, and the 24-hour outage check can do its work.
        _source.Answers[("jumbo", 1)] = FakeOfferSource.Page();
        var failed = await _fetch.RunOnceAsync(["jumbo"], Token);

        Assert.Equal(["jumbo"], failed);
        Assert.Equal(before.FetchedAt, snapshot.Chain("jumbo")!.FetchedAt);
        Assert.Single(snapshot.Chain("jumbo")!.Offers);
        Assert.Contains(_app.Logs.Lines, line => line.StartsWith("Warning", StringComparison.Ordinal) && line.Contains("jumbo", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Run_AnEmptyAnswer_ForANeverFetchedChain_CountsAsFailed_AndAlertsOnce()
    {
        // No chain was ever fetched, and every chain answers no rows at all.
        AnswerAllChainsEmpty();

        var failed = await _fetch.RunOnceAsync(null, Token);

        Assert.Equal(16, failed.Count);
        var snapshot = _app.Services.GetRequiredService<OfferSnapshot>();
        foreach (var chain in StoreChainList.All)
        {
            var state = snapshot.Chain(chain.Key);
            Assert.NotNull(state);
            Assert.True(state.Down);
            Assert.Empty(state.Offers);
            Assert.Equal(DateTime.MinValue, state.FetchedAt);
        }

        // One error per chain, and the same empty answers do not log it again.
        var errors = () => _app.Logs.Lines.Count(line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains("never fetched", StringComparison.Ordinal));
        Assert.Equal(16, errors());
        await _fetch.RunOnceAsync(null, Token);
        Assert.Equal(16, errors());
    }

    [Fact]
    public async Task Run_APageThatFailsHalfway_KeepsTheChainsOlderOffers()
    {
        AnswerAllChainsWithOffers();
        await _fetch.RunOnceAsync(null, Token);
        var snapshot = _app.Services.GetRequiredService<OfferSnapshot>();
        var before = snapshot.Chain("jumbo")!;

        // A full first page with a total of 150 means a second one is asked; it fails.
        _source.Answers[("jumbo", 1)] = FakeOfferSource.Page(150, FullPage("jumbo"));
        var failed = await _fetch.RunOnceAsync(["jumbo"], Token);

        Assert.Equal(["jumbo"], failed);
        Assert.Contains(("jumbo", 2), _source.Calls);
        Assert.Equal(before.FetchedAt, snapshot.Chain("jumbo")!.FetchedAt);
        Assert.Single(snapshot.Chain("jumbo")!.Offers);
    }

    [Fact]
    public async Task Run_AShortPageInTheMiddle_KeepsTheChainsOlderOffers()
    {
        AnswerAllChainsWithOffers();
        await _fetch.RunOnceAsync(null, Token);
        var snapshot = _app.Services.GetRequiredService<OfferSnapshot>();
        var before = snapshot.Chain("jumbo")!;

        // The total names 150 rows: a short second page is not the end, and 110 rows are not the whole chain.
        _source.Answers[("jumbo", 1)] = FakeOfferSource.Page(150, FullPage("jumbo"));
        _source.Answers[("jumbo", 2)] = FakeOfferSource.Page(150, [.. Enumerable.Range(1, 10).Select(index => FakeOfferSource.Row("jumbo", "Courgette", $"p{index}"))]);

        var failed = await _fetch.RunOnceAsync(["jumbo"], Token);

        Assert.Equal(["jumbo"], failed);
        Assert.Equal(before.FetchedAt, snapshot.Chain("jumbo")!.FetchedAt);
        Assert.Single(snapshot.Chain("jumbo")!.Offers);
    }

    [Fact]
    public async Task Run_ASourceThatIgnoresThePage_StopsAfterThePagesTheTotalNames()
    {
        AnswerAllChainsEmpty();
        // Every page answers the same 100 rows; the total names 250, so three pages are asked, no more.
        foreach (var page in new[] { 1, 2, 3 })
        {
            _source.Answers[("jumbo", page)] = FakeOfferSource.Page(250, FullPage("jumbo"));
        }

        var failed = await _fetch.RunOnceAsync(["jumbo"], Token);

        Assert.Equal(["jumbo"], failed);
        Assert.Equal([("jumbo", 1), ("jumbo", 2), ("jumbo", 3)], _source.Calls);
    }

    [Fact]
    public async Task Run_ARetryFetchesOnlyTheFailedChains()
    {
        AnswerAllChainsWithOffers();
        _source.Answers.Remove(("jumbo", 1));
        var failed = await _fetch.RunOnceAsync(null, Token);
        Assert.Equal(["jumbo"], failed);
        _source.Calls.Clear();

        _source.Answers[("jumbo", 1)] = FakeOfferSource.Page(FakeOfferSource.Row("jumbo", "Courgette"));
        var retried = await _fetch.RunOnceAsync(failed, Token);

        Assert.Empty(retried);
        Assert.Equal([("jumbo", 1)], _source.Calls);
    }

    [Fact]
    public async Task Outage_OneErrorPerChainPerOutage_AndRecoveryResets()
    {
        var errors = () => _app.Logs.Lines.Count(line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains("offers of", StringComparison.Ordinal));

        // Every chain fails: each is an outage, one error each.
        await _fetch.RunOnceAsync(null, Token);
        Assert.Equal(16, errors());

        // The same outage does not log again.
        await _fetch.RunOnceAsync(null, Token);
        Assert.Equal(16, errors());

        // Recovery: every chain answers, no new error.
        AnswerAllChainsWithOffers();
        await _fetch.RunOnceAsync(null, Token);
        Assert.Equal(16, errors());

        // A new outage once the offers are 24 hours old: one new error per chain.
        _app.Clock.Advance(TimeSpan.FromHours(25));
        foreach (var key in _source.Answers.Keys.ToList())
        {
            _source.Answers.Remove(key);
        }

        await _fetch.RunOnceAsync(null, Token);
        Assert.Equal(32, errors());
    }

    [Fact]
    public async Task Outage_ASingleFailedTryIsAWarning_NotAnError()
    {
        AnswerAllChainsWithOffers();
        await _fetch.RunOnceAsync(null, Token);
        var errors = _app.Logs.Lines.Count(line => line.StartsWith("Error", StringComparison.Ordinal));

        _source.Answers.Remove(("jumbo", 1));
        await _fetch.RunOnceAsync(["jumbo"], Token);

        Assert.Equal(errors, _app.Logs.Lines.Count(line => line.StartsWith("Error", StringComparison.Ordinal)));
        Assert.Contains(_app.Logs.Lines, line => line.StartsWith("Warning", StringComparison.Ordinal) && line.Contains("jumbo", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Snapshot_TheFileKeepsTheOffers_AndARestartFetchesNothing()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"rsipe-test-restart-{Guid.NewGuid():N}");
        AppFactory? first = null;
        AppFactory? second = null;
        try
        {
            first = new AppFactory
            {
                LoginEnabled = true,
                OffersFolder = folder,
                OfferSource = _source,
                LogoSource = _logos,
                Settings = new Dictionary<string, string?> { ["Offers:Enabled"] = "true" },
            };
            await first.MigrateDatabaseAsync(Token);
            var fetch = first.Services.GetRequiredService<OffersFetchService>();
            fetch.RequestDelay = TimeSpan.Zero;
            fetch.LogoInterval = TimeSpan.Zero;
            AnswerAllChainsWithOffers();
            await fetch.RunOnceAsync(null, Token);
            Assert.True(File.Exists(Path.Combine(folder, "offers.json")));

            // A new app over the same folder: the file is read, and no request goes out.
            var secondSource = new FakeOfferSource();
            second = new AppFactory
            {
                LoginEnabled = true,
                OffersFolder = folder,
                OfferSource = secondSource,
                LogoSource = new FakeLogoSource(),
                Settings = new Dictionary<string, string?> { ["Offers:Enabled"] = "true" },
            };
            await second.MigrateDatabaseAsync(Token);
            var snapshot = second.Services.GetRequiredService<OfferSnapshot>();
            var jumbo = snapshot.Chain("jumbo");
            Assert.NotNull(jumbo);
            Assert.Single(jumbo.Offers);
            Assert.Empty(secondSource.Calls);
        }
        finally
        {
            if (second is not null)
            {
                await second.DisposeAsync();
            }

            if (first is not null)
            {
                await first.DisposeAsync();
            }

            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public async Task RunWithRetry_AFailedRun_RetriesTheFailedChainsAfterTheRetryDelay()
    {
        _fetch.RetryDelay = TimeSpan.FromMinutes(30);
        // No chain answers: the run fails them all.
        var running = _fetch.RunWithRetryAsync(null, Token);
        await WaitForAsync(() => _app.Clock.PendingTimers == 1, "the retry wait");
        Assert.Equal(16, _source.Calls.Count);

        // The retry waits on the clock, not on a real timer.
        _app.Clock.Advance(TimeSpan.FromMinutes(29));
        Assert.Equal(16, _source.Calls.Count);
        _app.Clock.Advance(TimeSpan.FromMinutes(1));
        await WaitForAsync(() => _source.Calls.Count == 32, "the retry run");
        await running;
    }

    [Fact]
    public async Task RunOnce_TheRequestsKeepTheirPaceOnTheClock()
    {
        _fetch.RequestDelay = TimeSpan.FromMinutes(1);
        AnswerAllChainsEmpty();

        var running = _fetch.RunOnceAsync(null, Token);
        await WaitForAsync(() => _app.Clock.PendingTimers == 1, "the wait between requests");
        Assert.Single(_source.Calls);

        // Each minute on the clock sends one more request; no real time passes in between.
        for (var sent = 2; sent <= 16; sent++)
        {
            _app.Clock.Advance(TimeSpan.FromMinutes(1));
            await WaitForAsync(() => _source.Calls.Count == sent, $"request {sent}");
            if (sent < 16)
            {
                await WaitForAsync(() => _app.Clock.PendingTimers == 1, $"the wait before request {sent + 1}");
            }
        }

        await running;
    }

    [Fact]
    public async Task Execute_RunsAtTheScheduledTime_AndKeepsGoingAfterAFailure()
    {
        _fetch.RetryDelay = TimeSpan.FromMinutes(30);
        await _fetch.StartAsync(Token);
        try
        {
            // The first wait is until the next 06:00 or 18:00 Amsterdam time; no request goes out before it.
            await WaitForAsync(() => _app.Clock.PendingTimers == 1, "the wait for the scheduled time");
            Assert.Empty(_source.Calls);
            _app.Clock.Advance(_fetch.NextRun(_app.Clock.GetUtcNow()) - _app.Clock.GetUtcNow());
            await WaitForAsync(() => _source.Calls.Count == 16, "the scheduled run");

            // Every chain failed: the retry waits 30 minutes on the clock, then runs.
            await WaitForAsync(() => _app.Clock.PendingTimers == 1, "the retry wait");
            _app.Clock.Advance(TimeSpan.FromMinutes(30));
            await WaitForAsync(() => _source.Calls.Count == 32, "the retry run");
        }
        finally
        {
            await _fetch.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task RunWithRetry_ARunThatThrows_IsLogged_AndTheNextRunStillHappens()
    {
        var clock = new TestClock();
        var source = new ThrowingOfferSource();
        var fetch = ManualFetch(source, clock, out var logs);

        await fetch.RunWithRetryAsync(null, Token);
        await fetch.RunWithRetryAsync(null, Token);

        Assert.Equal(2, source.Calls);
        Assert.Equal(2, logs.Lines.Count(line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains("The offers fetch failed", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Run_AWaitOverTheRetryDelay_CountsTheChainAsFailed_WithoutWaiting()
    {
        var clock = new TestClock();
        var source = new SequenceOfferSource(new OfferPageAnswer(OfferPageStatus.RetryLater, [], false, TimeSpan.FromMinutes(31), 0));
        var fetch = ManualFetch(source, clock, out _);
        fetch.RetryDelay = TimeSpan.FromMinutes(30);

        var failed = await fetch.RunOnceAsync(["jumbo"], Token);

        Assert.Equal(["jumbo"], failed);
        Assert.Equal(1, source.Calls);
        Assert.Equal(0, clock.PendingTimers);
    }

    [Fact]
    public async Task Run_AShortRetryAfter_WaitsOnTheClock_ThenAsksThePageOnceMore()
    {
        var clock = new TestClock();
        var source = new SequenceOfferSource(
            new OfferPageAnswer(OfferPageStatus.RetryLater, [], false, TimeSpan.FromMinutes(10), 0),
            OfferPageAnswer.Failed);
        var fetch = ManualFetch(source, clock, out _);
        fetch.RetryDelay = TimeSpan.FromMinutes(30);

        var running = fetch.RunOnceAsync(["jumbo"], Token);
        await WaitForAsync(() => clock.PendingTimers == 1, "the wait the source asks for");
        Assert.Equal(1, source.Calls);

        clock.Advance(TimeSpan.FromMinutes(10));
        var failed = await running;

        Assert.Equal(2, source.Calls);
        Assert.Equal(["jumbo"], failed);
    }

    // Every chain answers one row of its own, so a full run succeeds for all of them.
    private void AnswerAllChainsWithOffers()
    {
        foreach (var chain in StoreChainList.All)
        {
            _source.Answers[(chain.Key, 1)] = FakeOfferSource.Page(FakeOfferSource.Row(chain.Key, "Courgette"));
        }
    }

    private void AnswerAllChainsEmpty()
    {
        foreach (var chain in StoreChainList.All)
        {
            _source.Answers[(chain.Key, 1)] = FakeOfferSource.Page();
        }
    }

    private static OfferProductRow[] FullPage(string key) =>
        [.. Enumerable.Range(1, IOfferSource.PageSize).Select(index => FakeOfferSource.Row(key, "Courgette", $"p{index}"))];

    // Waits until the condition holds, polling in real time; the code under test runs on the test clock.
    private static async Task WaitForAsync(Func<bool> condition, string what)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }

    // A fetch service over a source the test drives, with no database and no logos: every chain fails, so no
    // catalogue is read.
    private OffersFetchService ManualFetch(IOfferSource source, TestClock clock, out LogCapture logs)
    {
        logs = new LogCapture();
        var folder = Path.Combine(Path.GetTempPath(), $"rsipe-test-fetch-{Guid.NewGuid():N}");
        _manualFolders.Add(folder);
        var fetch = new OffersFetchService(
            new ServiceCollection().BuildServiceProvider(),
            new OfferSnapshot(Path.Combine(folder, "offers.json"), NullLogger<OfferSnapshot>.Instance),
            new LogoFiles(folder, NullLogger<LogoFiles>.Instance, []),
            source,
            new FakeLogoSource(),
            Options.Create(new OffersOptions { Enabled = true }),
            clock,
            new LoggerFactory([logs]).CreateLogger<OffersFetchService>());
        fetch.RequestDelay = TimeSpan.Zero;
        fetch.LogoInterval = TimeSpan.Zero;
        return fetch;
    }

    private sealed class ThrowingOfferSource : IOfferSource
    {
        public int Calls { get; private set; }

        public Task<OfferPageAnswer> GetPageAsync(string chainKey, int page, CancellationToken cancellationToken)
        {
            Calls++;
            throw new InvalidDataException("The answer could not be read");
        }
    }

    // Answers the calls in order, and repeats the last answer.
    private sealed class SequenceOfferSource(params OfferPageAnswer[] answers) : IOfferSource
    {
        public int Calls { get; private set; }

        public Task<OfferPageAnswer> GetPageAsync(string chainKey, int page, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(answers[Math.Min(Calls - 1, answers.Length - 1)]);
        }
    }
}
