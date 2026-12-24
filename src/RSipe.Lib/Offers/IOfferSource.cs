namespace RSipe.Lib.Offers;

/// <summary>
/// Reads the offers of a chain, one page at a time. One removable provider implements it
/// (<c>RSipe.Providers.PrijsProfeet</c>). A failed call does not throw: it returns a status.
/// </summary>
public interface IOfferSource
{
    /// <summary>The page size the source is asked for; the fetch loop divides the answer's total by it for the page count.</summary>
    const int PageSize = 100;

    /// <summary>
    /// Asks for one page of the chain's running offers. <see cref="OfferPageAnswer.FilterIgnored"/> is true when the
    /// source did not apply the chain filter (an unknown key gives every chain back, without an error).
    /// </summary>
    Task<OfferPageAnswer> GetPageAsync(string chainKey, int page, CancellationToken cancellationToken);
}

/// <summary>Downloads a store's logo file from the Wikimedia Commons file name. One provider implements it.</summary>
public interface ILogoSource
{
    /// <summary>
    /// Downloads the file with this Commons file name. The caller checks the bytes against the hash it keeps;
    /// the source only brings them in.
    /// </summary>
    Task<LogoAnswer> GetLogoAsync(string fileName, CancellationToken cancellationToken);
}

public enum OfferPageStatus
{
    Ok,

    /// <summary>The call failed, timed out or gave an answer that could not be read.</summary>
    Failed,

    /// <summary>The source asks to wait (a 429 or a 503): <see cref="OfferPageAnswer.RetryAfter"/> says how long.</summary>
    RetryLater,
}

/// <summary>
/// One page of a chain's offers. <see cref="Total"/> is the number of promotions the chain has in total, as the
/// source's docs name it: the fetch loop divides it by <see cref="IOfferSource.PageSize"/> for the page count, and
/// fails the chain when the rows collected differ from it. It counts only on an <see cref="OfferPageStatus.Ok"/>
/// answer.
/// </summary>
public sealed record OfferPageAnswer(OfferPageStatus Status, IReadOnlyList<OfferProductRow> Rows, bool FilterIgnored, TimeSpan? RetryAfter, int Total)
{
    public static OfferPageAnswer Failed { get; } = new(OfferPageStatus.Failed, [], false, null, 0);
}

public enum LogoStatus
{
    Ok,

    /// <summary>The call failed, timed out or gave an answer that could not be read.</summary>
    Failed,

    /// <summary>The source asks to wait (a 429): <see cref="LogoAnswer.RetryAfter"/> says how long.</summary>
    RetryLater,
}

public sealed record LogoAnswer(LogoStatus Status, byte[]? Bytes, TimeSpan? RetryAfter)
{
    public static LogoAnswer Failed { get; } = new(LogoStatus.Failed, null, null);
}
