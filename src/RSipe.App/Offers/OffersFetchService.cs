using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RSipe.App.Hosting;
using RSipe.DAL;
using RSipe.Lib.Offers;

namespace RSipe.App.Offers;

/// <summary>
/// Fetches the offers of every chain twice a day, around 06:00 and 18:00 Amsterdam time, and keeps the matched
/// ones in the snapshot. With <c>Offers:FetchAtStart</c> on, a start also runs one fetch a minute in, for what is
/// missing then: the chains without fresh offers and the logos without a file; with nothing missing it sends no
/// request, so a restart with a fresh copy does not call the source again. A chain counts as fetched only when all
/// its pages came in, every row is of that chain, the
/// answer does not say the filter was ignored, the rows collected match the answer's total, and the answer names at
/// least one row; otherwise the chain keeps its older offers. An empty answer never marks a chain fresh, so a source
/// that keeps answering empty trips the outage check for every chain. The requests stay under the source's limit of
/// 30 a minute. A failed run retries the
/// failed chains once after <see cref="RetryDelay"/>. A run that throws is logged and the next scheduled run still
/// happens, also when a scheduled time passed during the startup run. When a chain has no offers younger than 24
/// hours, one error is logged per outage, which reaches the
/// error alert; single failed tries are warnings. The outage check runs at the end of a run, never at the start
/// itself: a start with <c>FetchAtStart</c> fetches a minute in, and an error before that fetch would alert on
/// offers the fetch repairs. While the feature is off (<c>Offers:Enabled</c>), the service
/// does nothing. Every wait runs on the injected <see cref="TimeProvider"/>, so a test moves them with its clock.
/// </summary>
public sealed class OffersFetchService(
    IServiceProvider services,
    OfferSnapshot snapshot,
    LogoFiles logos,
    IOfferSource source,
    ILogoSource logoSource,
    IOptions<OffersOptions> options,
    TimeProvider clock,
    ILogger<OffersFetchService> logger) : BackgroundService
{
    /// <summary>The wait between two requests, so a minute holds under 30 of them.</summary>
    internal TimeSpan RequestDelay { get; set; } = TimeSpan.FromMilliseconds(2100);

    /// <summary>The wait between two logo downloads: at most one file a minute.</summary>
    internal TimeSpan LogoInterval { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>The wait before a failed run retries its failed chains.</summary>
    internal TimeSpan RetryDelay { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>The wait after the start before the startup run decides what is missing. An app that stops inside
    /// it sends nothing.</summary>
    internal TimeSpan StartupDelay { get; set; } = TimeSpan.FromMinutes(1);

    private DateTimeOffset _lastRequest = DateTimeOffset.MinValue;
    private DateTimeOffset _lastLogo = DateTimeOffset.MinValue;
    // After a 429 on a logo, no logo is fetched before this instant; a later run goes on.
    private DateTimeOffset _logosNotBefore = DateTimeOffset.MinValue;

    /// <summary>The next 06:00 or 18:00 Amsterdam time after <paramref name="utcNow"/>, as a UTC instant.</summary>
    internal DateTimeOffset NextRun(DateTimeOffset utcNow)
    {
        var local = TimeZoneInfo.ConvertTime(utcNow, AmsterdamTime.Zone);
        var today = local.Date;
        var next = new[] { today.AddHours(6), today.AddHours(18) }
            .Select(time => new DateTimeOffset(time, AmsterdamTime.Zone.GetUtcOffset(time)))
            .Where(time => time > utcNow)
            .OrderBy(time => time)
            .FirstOrDefault();
        if (next == default)
        {
            var tomorrow = today.AddDays(1).AddHours(6);
            next = new DateTimeOffset(tomorrow, AmsterdamTime.Zone.GetUtcOffset(tomorrow));
        }

        return next.ToUniversalTime();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            logger.LogInformation("The offers are off (Offers:Enabled); nothing is fetched");
            return;
        }

        try
        {
            // Taken before the startup run, so a scheduled time that passes during it still runs right after.
            var nextScheduled = NextRun(clock.GetUtcNow());
            if (options.Value.FetchAtStart)
            {
                await Task.Delay(StartupDelay, clock, stoppingToken);
                await RunAtStartAsync(stoppingToken);
            }

            while (true)
            {
                var wait = nextScheduled - clock.GetUtcNow();
                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait, clock, stoppingToken);
                }

                await RunWithRetryAsync(null, stoppingToken);
                nextScheduled = NextRun(clock.GetUtcNow());
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host stops: the wait throws.
        }
    }

    // One run at a start, for what is missing then: the chains without fresh offers and the logos without a
    // file. With nothing missing it does nothing, so a restart over a fresh copy calls the source no more.
    private async Task RunAtStartAsync(CancellationToken stoppingToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var chains = StoreChainList.All
            .Where(chain => snapshot.Chain(chain.Key) is not { } state || !OfferFreshness.IsYoung(state.FetchedAt, now))
            .Select(chain => chain.Key)
            .ToList();
        var missingLogos = logos.Logos.Count(logo => logos.NeedsFetch(logo.ChainKey));
        if (chains.Count == 0 && missingLogos == 0)
        {
            return;
        }

        logger.LogInformation("The startup fetch runs for {Chains} chains and {Logos} logos that are missing", chains.Count, missingLogos);
        await RunWithRetryAsync(chains, stoppingToken);
    }

    /// <summary>One run, over every chain or over <paramref name="onlyChains"/>, and one retry of its failed chains
    /// after <see cref="RetryDelay"/>.</summary>
    internal async Task RunWithRetryAsync(IReadOnlyList<string>? onlyChains, CancellationToken stoppingToken)
    {
        var failed = await RunCatchingAsync(onlyChains, stoppingToken);
        if (failed.Count > 0)
        {
            await Task.Delay(RetryDelay, clock, stoppingToken);
            await RunCatchingAsync(failed, stoppingToken);
        }
    }

    // A run that throws (the database, a number too long to parse) must not stop the app: the host's default
    // stops on an exception from a background service. It is logged, and the next scheduled run still happens.
    private async Task<IReadOnlyList<string>> RunCatchingAsync(IReadOnlyList<string>? onlyChains, CancellationToken cancellationToken)
    {
        try
        {
            return await RunOnceAsync(onlyChains, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The offers fetch failed");
            return [];
        }
    }

    /// <summary>
    /// Runs one fetch over every chain, or only over <paramref name="onlyChains"/> (a retry, or the startup run); an
    /// empty list asks no chain and still fetches the missing logos. Returns the keys of the chains that failed.
    /// Tests call this directly, with the delays set to zero.
    /// </summary>
    public async Task<IReadOnlyList<string>> RunOnceAsync(IReadOnlyList<string>? onlyChains, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled)
        {
            return [];
        }

        var keys = onlyChains ?? [.. StoreChainList.All.Select(chain => chain.Key)];
        var failed = new List<string>();
        OfferMatcher? matcher = null;
        foreach (var key in keys)
        {
            var rows = await FetchChainAsync(key, cancellationToken);
            if (rows is null)
            {
                failed.Add(key);
                continue;
            }

            matcher ??= await LoadMatcherAsync(cancellationToken);
            snapshot.Replace(new ChainSnapshot(key, clock.GetUtcNow().UtcDateTime, Down: false, MatchRows(matcher, key, rows)));
        }

        EvaluateOutages();
        await FetchLogosAsync(cancellationToken);
        return failed;
    }

    // All pages of one chain, or null when the chain keeps its older offers: a page that fails, a filter the source
    // ignored, a row of another chain, a row count that differs from the answer's total, or an answer that names no
    // offers. The total says how many pages there are, so a short page in the middle is not the end, and a source
    // that ignores the page number stops after the pages the total names.
    private async Task<List<OfferProductRow>?> FetchChainAsync(string key, CancellationToken cancellationToken)
    {
        var first = await GetPageAsync(key, 1, cancellationToken);
        if (first.Status != OfferPageStatus.Ok)
        {
            logger.LogWarning("The offers of {Chain} were not fetched: page 1 failed", key);
            return null;
        }

        if (first.FilterIgnored)
        {
            logger.LogWarning("The offers of {Chain} were not fetched: the source ignored the chain filter", key);
            return null;
        }

        if (first.Rows.Any(row => row.Retailer != key))
        {
            logger.LogWarning("The offers of {Chain} were not fetched: page 1 holds another chain's rows", key);
            return null;
        }

        var rows = new List<OfferProductRow>(first.Rows);
        var pages = (first.Total + IOfferSource.PageSize - 1) / IOfferSource.PageSize;
        for (var page = 2; page <= pages; page++)
        {
            var answer = await GetPageAsync(key, page, cancellationToken);
            if (answer.Status != OfferPageStatus.Ok)
            {
                logger.LogWarning("The offers of {Chain} were not fetched: page {Page} failed", key, page);
                return null;
            }

            if (answer.FilterIgnored)
            {
                logger.LogWarning("The offers of {Chain} were not fetched: the source ignored the chain filter", key);
                return null;
            }

            if (answer.Rows.Any(row => row.Retailer != key))
            {
                logger.LogWarning("The offers of {Chain} were not fetched: page {Page} holds another chain's rows", key, page);
                return null;
            }

            rows.AddRange(answer.Rows);
        }

        if (rows.Count != first.Total)
        {
            logger.LogWarning("The offers of {Chain} were not fetched: {Rows} rows came in, the answer names {Total}", key, rows.Count, first.Total);
            return null;
        }

        // An answer with no rows at all is never a good fetch: a source that keeps answering empty would keep every
        // chain fresh, and the 24-hour outage check would never fire. The chain keeps its older offers (or none),
        // counts as failed, and the outage check alerts once per empty period.
        if (first.Total == 0)
        {
            logger.LogWarning("The offers of {Chain} were not fetched: the answer names no offers", key);
            return null;
        }

        return rows;
    }

    private async Task<OfferPageAnswer> GetPageAsync(string key, int page, CancellationToken cancellationToken)
    {
        await WaitTurnAsync(cancellationToken);
        var answer = await source.GetPageAsync(key, page, cancellationToken);
        if (answer.Status == OfferPageStatus.RetryLater)
        {
            // The source asks to wait. A wait over the retry delay would block every chain behind it, so the chain
            // counts as failed and the run's retry comes back to it. A shorter wait is waited out, and the page
            // is asked once more.
            var wait = answer.RetryAfter ?? TimeSpan.FromSeconds(30);
            if (wait > RetryDelay)
            {
                logger.LogWarning("The offers of {Chain} were not fetched: the source asks to wait {Wait}", key, wait);
                return OfferPageAnswer.Failed;
            }

            await Task.Delay(wait, clock, cancellationToken);
            await WaitTurnAsync(cancellationToken);
            answer = await source.GetPageAsync(key, page, cancellationToken);
        }

        return answer;
    }

    private async Task WaitTurnAsync(CancellationToken cancellationToken)
    {
        var wait = RequestDelay - (clock.GetUtcNow() - _lastRequest);
        if (wait > TimeSpan.Zero)
        {
            await Task.Delay(wait, clock, cancellationToken);
        }

        _lastRequest = clock.GetUtcNow();
    }

    private async Task<OfferMatcher> LoadMatcherAsync(CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<RSipeDbContext>();
        var ingredients = await database.Ingredients.AsNoTracking()
            .Select(row => new OfferIngredient(row.Id, row.NameNl, row.PluralNl, row.ShortNames, row.Section, row.IsStaple == true, row.GramsPerPiece))
            .ToListAsync(cancellationToken);
        return new OfferMatcher(ingredients);
    }

    // The rows that run today with a lower price, matched to their ingredients. Only matched offers are kept.
    private List<MatchedOffer> MatchRows(OfferMatcher matcher, string key, List<OfferProductRow> rows)
    {
        var today = AmsterdamTime.Today(clock);
        var matched = new List<MatchedOffer>();
        foreach (var row in rows)
        {
            if (!OfferFreshness.RunsOn(row.ValidFrom, row.ValidUntil, today))
            {
                continue;
            }

            if (OfferPricing.Prices(row) is not { } prices)
            {
                continue;
            }

            var pack = OfferPricing.Pack(row.Quantity);
            var deal = new OfferDeal(
                key,
                row.ProductId,
                row.Name,
                prices.Price,
                prices.NormalPrice,
                prices.LoyaltyProgram,
                row.MultiBuyQuantity,
                row.MultiBuyPrice,
                pack?.Amount,
                pack?.Unit,
                row.ValidFrom,
                row.ValidUntil);
            foreach (var ingredientId in matcher.Match(row))
            {
                matched.Add(new MatchedOffer(ingredientId, deal));
            }
        }

        return matched;
    }

    // One error per outage: a chain whose offers are 24 hours old or more. The down flag lives in the snapshot
    // file, so a restart does not log the same outage again. This runs at the end of a run, never at the start
    // itself: with FetchAtStart a run a minute in decides, and an error before it would alert on old offers.
    private void EvaluateOutages()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var chain in StoreChainList.All)
        {
            var state = snapshot.Chain(chain.Key);
            if (state is null)
            {
                logger.LogError("The offers of {Chain} were never fetched", chain.Key);
                snapshot.Replace(new ChainSnapshot(chain.Key, DateTime.MinValue, Down: true, []));
                continue;
            }

            var down = !OfferFreshness.IsYoung(state.FetchedAt, now);
            if (down && !state.Down)
            {
                logger.LogError("The offers of {Chain} are older than 24 hours", chain.Key);
                snapshot.Replace(state with { Down = true });
            }
            else if (!down && state.Down)
            {
                snapshot.Replace(state with { Down = false });
            }
        }
    }

    // The logos that are still missing, one file a minute. A 429 stops the loop until the wait the source asked
    // for has passed; a later run goes on, so a long wait blocks no offer run.
    private async Task FetchLogosAsync(CancellationToken cancellationToken)
    {
        if (clock.GetUtcNow() < _logosNotBefore)
        {
            return;
        }

        foreach (var logo in logos.Logos)
        {
            if (!logos.NeedsFetch(logo.ChainKey))
            {
                continue;
            }

            var wait = LogoInterval - (clock.GetUtcNow() - _lastLogo);
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, clock, cancellationToken);
            }

            _lastLogo = clock.GetUtcNow();
            var answer = await logoSource.GetLogoAsync(logo.FileName, cancellationToken);
            if (answer.Status == LogoStatus.RetryLater)
            {
                _logosNotBefore = clock.GetUtcNow() + (answer.RetryAfter ?? TimeSpan.FromMinutes(1));
                logger.LogWarning("The logos wait until {NotBefore}: the source asks for a pause", _logosNotBefore);
                return;
            }

            if (answer.Status == LogoStatus.Ok && answer.Bytes is { } bytes)
            {
                logos.Store(logo.ChainKey, bytes);
            }
            else
            {
                logger.LogWarning("The logo of {Chain} could not be fetched; the next run tries again", logo.ChainKey);
            }
        }
    }
}
