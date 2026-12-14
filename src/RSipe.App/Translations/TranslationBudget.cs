using Microsoft.Extensions.Options;

namespace RSipe.App.Translations;

/// <summary>Counts the provider calls of the current UTC day against <see cref="TranslationOptions.DailyCap"/>. In memory.</summary>
public sealed class TranslationBudget(TimeProvider clock, IOptions<TranslationOptions> options)
{
    private readonly object _lock = new();
    private DateOnly _day;
    private int _used;

    /// <summary>Takes one call from today's budget; returns false when the cap is reached.</summary>
    public bool TryTake()
    {
        lock (_lock)
        {
            var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
            if (today != _day)
            {
                _day = today;
                _used = 0;
            }

            if (_used >= options.Value.DailyCap)
                return false;

            _used++;
            return true;
        }
    }
}
