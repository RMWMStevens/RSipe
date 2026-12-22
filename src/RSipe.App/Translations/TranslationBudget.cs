using Microsoft.Extensions.Options;

namespace RSipe.App.Translations;

/// <summary>Whether a provider call may be made now.</summary>
public enum TranslationAllowance
{
    Taken,

    /// <summary>The cap of all authors together is reached: no call today.</summary>
    DayUsedUp,

    /// <summary>This author's cap is reached: the others' recipes still go.</summary>
    AuthorUsedUp,
}

/// <summary>
/// Counts the provider calls of the current UTC day against <see cref="TranslationOptions.DailyCap"/>, and those for one author's
/// recipes and variations against <see cref="TranslationOptions.AuthorDailyCap"/>. In memory.
/// </summary>
public sealed class TranslationBudget(TimeProvider clock, IOptions<TranslationOptions> options)
{
    private readonly object _lock = new();
    private readonly Dictionary<int, int> _byAuthor = [];
    private DateOnly _day;
    private int _used;

    /// <summary>Takes one call from today's budget, for a recipe or variation of <paramref name="author"/>.</summary>
    public TranslationAllowance TryTake(int author)
    {
        lock (_lock)
        {
            var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
            if (today != _day)
            {
                _day = today;
                _used = 0;
                _byAuthor.Clear();
            }

            if (_used >= options.Value.DailyCap)
                return TranslationAllowance.DayUsedUp;

            var byAuthor = _byAuthor.GetValueOrDefault(author);
            if (byAuthor >= options.Value.AuthorDailyCap)
                return TranslationAllowance.AuthorUsedUp;

            _used++;
            _byAuthor[author] = byAuthor + 1;
            return TranslationAllowance.Taken;
        }
    }
}
