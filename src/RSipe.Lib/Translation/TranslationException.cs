namespace RSipe.Lib.Translation;

/// <summary>Why a translation call failed. The sweep stops for now on every kind but <see cref="BadAnswer"/>.</summary>
public enum TranslationFailure
{
    /// <summary>The provider refused the key (401, 403).</summary>
    Unauthorized,

    /// <summary>The provider's API allowance is used up (402).</summary>
    CreditUsedUp,

    /// <summary>Too many calls (429).</summary>
    RateLimited,

    /// <summary>The answer was not the JSON the request asked for.</summary>
    BadAnswer,

    /// <summary>A time-out, a network error or a 5xx.</summary>
    Unavailable,
}

public sealed class TranslationException(TranslationFailure failure, string message, Exception? inner = null) : Exception(message, inner)
{
    public TranslationFailure Failure { get; } = failure;
}
