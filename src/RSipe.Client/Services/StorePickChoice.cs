using RSipe.Lib.Offers;

namespace RSipe.Client.Services;

/// <summary>
/// The member's pick of supermarket chains on the offers page. A toggle shows at once and is saved. A toggle made
/// while a save runs is sent after it, so the last set wins. A save that fails puts back the set the server has.
/// </summary>
public sealed class StorePickChoice(StoreChains stored, Func<StoreChains, Task<ApiOutcome>> save)
{
    private StoreChains _stored = stored;

    /// <summary>The chains shown as picked.</summary>
    public StoreChains Picked { get; private set; } = stored;

    public bool Saving { get; private set; }

    /// <summary>True after a save failed, until the next toggle.</summary>
    public bool Failed { get; private set; }

    /// <summary>
    /// Adds or takes out <paramref name="chain"/> and saves. Returns how the save ended: <see cref="ApiOutcome.Ok"/>
    /// also when a running save takes this toggle along.
    /// </summary>
    public async Task<ApiOutcome> ToggleAsync(StoreChains chain)
    {
        Picked ^= chain;
        Failed = false;
        if (Saving)
        {
            return ApiOutcome.Ok;
        }

        Saving = true;
        var outcome = ApiOutcome.Ok;
        while (outcome == ApiOutcome.Ok && Picked != _stored)
        {
            var sending = Picked;
            outcome = await save(sending);
            if (outcome == ApiOutcome.Ok)
            {
                _stored = sending;
            }
            else
            {
                Picked = _stored;
                Failed = true;
            }
        }

        Saving = false;
        return outcome;
    }
}
