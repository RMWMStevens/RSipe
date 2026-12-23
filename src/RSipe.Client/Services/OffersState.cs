using Microsoft.Extensions.Logging;
using RSipe.Lib.Offers;

namespace RSipe.Client.Services;

/// <summary>
/// Knows whether the server has the offers feature on. Scoped like the API it calls, which in the browser is one
/// instance per app run. The start screen asks after each load of its list until there is an answer, so the
/// "Offers" button shows only when the server has the feature. A 404 of the pick call means the feature is off; a failed call leaves the answer unknown, and
/// the next ask tries again.
/// </summary>
public sealed class OffersState(OffersApi api, ILogger<OffersState> logger)
{
    private Task? _asking;

    /// <summary>True when the server has the feature on, false when it is off, null while not asked yet.</summary>
    public bool? Available { get; private set; }

    /// <summary>Raised when <see cref="Available"/> gets its answer.</summary>
    public event Action? Changed;

    /// <summary>Asks the server once; further calls wait for the same answer.</summary>
    public async Task EnsureAsync()
    {
        if (Available is not null)
        {
            return;
        }

        await (_asking ??= AskAsync());
        if (Available is null)
        {
            // No answer: the next call asks again. Reset here, not inside the call, so a call that completes
            // synchronously cannot leave a finished wait in place.
            _asking = null;
        }
    }

    private async Task AskAsync()
    {
        var result = await api.ReadPickAsync();
        if (result.IsOk)
        {
            Available = true;
        }
        else if (result.Outcome == ApiOutcome.NotFound)
        {
            Available = false;
        }
        else
        {
            // No answer: ask again next time. The button stays away until then.
            logger.LogWarning("The offers could not be asked about: {Outcome}", result.Outcome);
            return;
        }

        Changed?.Invoke();
    }
}
