using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RSipe.DAL;
using RSipe.Lib.Offers;

namespace RSipe.App.Offers;

/// <summary>
/// Fetches the offers of every chain twice a day, around 06:00 and 18:00 Amsterdam time, and keeps the matched
/// ones in the snapshot. A chain counts as fetched only when all its pages came in, every row is of that chain and
/// the source did not ignore the filter; otherwise the chain keeps its older offers. The requests stay under the
/// source's limit of 30 a minute. A failed run retries the failed chains once after <see cref="RetryDelay"/>.
/// When a chain has no offers younger than 24 hours, one error is logged per outage, which reaches the error alert;
/// single failed tries are warnings. While the feature is off (<c>Offers:Enabled</c>), the service does nothing.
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

    private readonly TimeZoneInfo _amsterdam = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");
    private DateTimeOffset _lastRequest = DateTimeOffset.MinValue;
    private DateTimeOffset _lastLogo = DateTimeOffset.MinValue;

    /// <summary>The next 06:00 or 18:00 Amsterdam time after <paramref name="utcNow"/>, as a UTC instant.</summary>
    internal DateTimeOffset NextRun(DateTimeOffset utcNow)
    {
        var local = TimeZoneInfo.ConvertTime(utcNow, _amsterdam);
        var today = local.Date;
        var next = new[] { today.AddHours(6), today.AddHours(18) }
            .Select(time => new DateTimeOffset(time, _amsterdam.GetUtcOffset(time)))
            .Where(time => time > utcNow)
            .OrderBy(time => time)
            .FirstOrDefault();
        if (next == default)
        {
            var tomorrow = today.AddDays(1).AddHours(6);
            next = new DateTimeOffset(tomorrow, _amsterdam.GetUtcOffset(tomorrow));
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

        // A restart reads the file the snapshot loaded; no request goes out for it. Only the outage check runs,
        // and only for chains that were fetched before: a chain that never was is not an outage yet.
        EvaluateOutages(atStartup: true);
        while (!stoppingToken.IsCancellationRequested)
        {
            var wait = NextRun(clock.GetUtcNow()) - clock.GetUtcNow();
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, stoppingToken);
            }

            if (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            var failed = await RunOnceAsync(null, stoppingToken);
            if (failed.Count > 0 && !stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(RetryDelay, stoppingToken);
                if (!stoppingToken.IsCancellationRequested)
                {
                    await RunOnceAsync(failed, stoppingToken);
                }
            }
        }
    }

    /// <summary>
    /// Runs one fetch over every chain, or over <paramref name="onlyChains"/> when a retry names them. Returns the
    /// keys of the chains that failed. Tests call this directly, with the delays set to zero.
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
    // ignored, a row of another chain, or a row count that differs from the answer's total. The total says how many
    // pages there are, so a short page in the middle is not the end, and a source that ignores the page number
    // stops after the pages the total names.
    private async Task<List<OfferProductRow>?> FetchChainAsync(string key, CancellationToken cancellationToken)
    {
        var first = await GetPageAsync(key, 1, cancellationToken);
        if (first.Status != OfferPageStatus.Ok || first.FilterIgnored)
        {
            logger.LogWarning("The offers of {Chain} were not fetched: page 1 failed or the filter was ignored", key);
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
            if (answer.Status != OfferPageStatus.Ok || answer.FilterIgnored)
            {
                logger.LogWarning("The offers of {Chain} were not fetched: page {Page} failed or the filter was ignored", key, page);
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

        return rows;
    }

    private async Task<OfferPageAnswer> GetPageAsync(string key, int page, CancellationToken cancellationToken)
    {
        await WaitTurnAsync(cancellationToken);
        var answer = await source.GetPageAsync(key, page, cancellationToken);
        if (answer.Status == OfferPageStatus.RetryLater)
        {
            // The source asks to wait; one retry after that, then the chain keeps its older offers.
            await Task.Delay(answer.RetryAfter ?? TimeSpan.FromSeconds(30), cancellationToken);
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
            await Task.Delay(wait, cancellationToken);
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
        var today = Today();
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
    // file, so a restart does not log the same outage again. At startup a chain that was never fetched is left
    // alone: the first run decides whether it is an outage.
    private void EvaluateOutages(bool atStartup = false)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var chain in StoreChainList.All)
        {
            var state = snapshot.Chain(chain.Key);
            if (state is null)
            {
                if (atStartup)
                {
                    continue;
                }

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

    // The logos that are still missing, one file a minute; after a 429 the wait the source asks for.
    private async Task FetchLogosAsync(CancellationToken cancellationToken)
    {
        foreach (var logo in logos.Logos)
        {
            if (!logos.NeedsFetch(logo.ChainKey))
            {
                continue;
            }

            var wait = LogoInterval - (clock.GetUtcNow() - _lastLogo);
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, cancellationToken);
            }

            _lastLogo = clock.GetUtcNow();
            var answer = await logoSource.GetLogoAsync(logo.FileName, cancellationToken);
            if (answer.Status == LogoStatus.RetryLater)
            {
                await Task.Delay(answer.RetryAfter ?? TimeSpan.FromMinutes(1), cancellationToken);
                _lastLogo = clock.GetUtcNow();
                answer = await logoSource.GetLogoAsync(logo.FileName, cancellationToken);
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

    private DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), _amsterdam).DateTime);
}
