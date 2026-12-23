using RSipe.Lib.Offers;

namespace RSipe.Client.Services;

/// <summary>
/// The member's pick of supermarket chains on the offers page. A toggle shows at once and is saved. A toggle made
/// while a save runs is sent after it, so the last set wins. A save that fails puts back the set the server has. The
/// save loop is <see cref="ToggleChoice{TSet, TItem}"/>.
/// </summary>
public sealed class StorePickChoice(StoreChains stored, Func<StoreChains, Task<ApiOutcome>> save)
{
    private readonly ToggleChoice<StoreChains, StoreChains> _choice = new(stored, (picked, chain) => picked ^ chain, save);

    /// <summary>The chains shown as picked.</summary>
    public StoreChains Picked => _choice.Shown;

    public bool Saving => _choice.Saving;

    /// <summary>True after a save failed, until the next toggle.</summary>
    public bool Failed => _choice.Failed;

    /// <summary>The save loop running now, or null. The page awaits it before it asks for the offers.</summary>
    public Task<ApiOutcome>? Running => _choice.Running;

    /// <summary>
    /// Adds or takes out <paramref name="chain"/> and saves. Returns how the save ended: <see cref="ApiOutcome.Ok"/>
    /// also when a running save takes this toggle along.
    /// </summary>
    public Task<ApiOutcome> ToggleAsync(StoreChains chain) => _choice.ToggleAsync(chain);
}
