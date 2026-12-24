namespace RSipe.Client.Services;

/// <summary>
/// A set of flags the member toggles, saved on each tap. A toggle shows at once and is saved. A toggle made while a
/// save runs is sent after it, so the last set wins. A save that fails puts back the set the server has.
/// </summary>
/// <typeparam name="TSet">The set of flags, as the server stores it.</typeparam>
/// <typeparam name="TItem">What one tap names.</typeparam>
public sealed class ToggleChoice<TSet, TItem>(TSet stored, Func<TSet, TItem, TSet> toggle, Func<TSet, Task<ApiOutcome>> save)
{
    private TSet _stored = stored;
    private Task<ApiOutcome>? _running;

    /// <summary>The set shown now.</summary>
    public TSet Shown { get; private set; } = stored;

    public bool Saving { get; private set; }

    /// <summary>True after a save failed, until the next toggle.</summary>
    public bool Failed { get; private set; }

    /// <summary>The save loop running now, or null. A page awaits it before it reads the set back from the server.</summary>
    public Task<ApiOutcome>? Running => _running;

    /// <summary>
    /// Adds or takes out <paramref name="item"/> and saves. Returns how the save ended: <see cref="ApiOutcome.Ok"/>
    /// also when a running save takes this toggle along.
    /// </summary>
    public async Task<ApiOutcome> ToggleAsync(TItem item)
    {
        Shown = toggle(Shown, item);
        Failed = false;
        // A completed loop is no loop: a toggle in the window before its caller clears _running still saves.
        if (_running is { IsCompleted: false })
        {
            return ApiOutcome.Ok;
        }

        var loop = SaveLoopAsync();
        _running = loop;
        var outcome = await loop;
        // A newer toggle may have started its own loop meanwhile; that one clears _running.
        if (ReferenceEquals(_running, loop))
        {
            _running = null;
        }

        return outcome;
    }

    private async Task<ApiOutcome> SaveLoopAsync()
    {
        Saving = true;
        var outcome = ApiOutcome.Ok;
        while (outcome == ApiOutcome.Ok && !EqualityComparer<TSet>.Default.Equals(Shown, _stored))
        {
            var sending = Shown;
            outcome = await save(sending);
            if (outcome == ApiOutcome.Ok)
            {
                _stored = sending;
            }
            else
            {
                Shown = _stored;
                Failed = true;
            }
        }

        Saving = false;
        return outcome;
    }
}
