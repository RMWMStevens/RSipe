using RSipe.Lib.Week;

namespace RSipe.Client.Services;

/// <summary>
/// The shopping days of one plan on the week page. A toggle shows at once and is saved. A toggle made while a save runs is
/// sent after it, so the last set wins. A save that fails puts back the set the server has. The save loop is
/// <see cref="ToggleChoice{TSet, TItem}"/>.
/// </summary>
public sealed class ShoppingDaysChoice(int? groupId, ShoppingDays stored, Func<WeekShoppingDays, Task<ApiOutcome>> save)
{
    private readonly ToggleChoice<ShoppingDays, DayOfWeek> _choice = new(
        stored,
        (days, day) => days ^ WeekTrips.Of(day),
        days => save(new WeekShoppingDays(groupId, days)));

    public int? GroupId { get; } = groupId;

    /// <summary>The days shown.</summary>
    public ShoppingDays Days => _choice.Shown;

    public bool Saving => _choice.Saving;

    /// <summary>The toggles so far. A read that started before a toggle holds older days than the choice.</summary>
    public int Toggles { get; private set; }

    /// <summary>True after a save failed, until the next toggle.</summary>
    public bool Failed => _choice.Failed;

    /// <summary>
    /// Adds or takes out <paramref name="day"/> and saves. Returns how the save ended: <see cref="ApiOutcome.Ok"/> also when
    /// a running save takes this toggle along.
    /// </summary>
    public async Task<ApiOutcome> ToggleAsync(DayOfWeek day)
    {
        Toggles++;
        return await _choice.ToggleAsync(day);
    }
}
