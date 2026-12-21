namespace RSipe.Lib.Import;

/// <summary>Why a read by <see cref="IRecipeReader"/> failed.</summary>
public enum RecipeReadFailure
{
    /// <summary>The provider refused the key (401, 403).</summary>
    Unauthorized,

    /// <summary>The provider's API allowance is used up (402).</summary>
    CreditUsedUp,

    /// <summary>Too many calls (429).</summary>
    RateLimited,

    /// <summary>The answer was not the JSON that was asked for.</summary>
    BadAnswer,

    /// <summary>A network error or a 5xx.</summary>
    Unavailable,

    /// <summary>The call ran past its time-out.</summary>
    TimedOut,
}

/// <summary>A failed read. The message holds no photo and no text, so it may be logged.</summary>
public sealed class RecipeReadException(RecipeReadFailure failure, string message, Exception? inner = null) : Exception(message, inner)
{
    public RecipeReadFailure Failure { get; } = failure;
}
