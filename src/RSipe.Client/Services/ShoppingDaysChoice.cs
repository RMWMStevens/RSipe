using RSipe.Lib.Week;

namespace RSipe.Client.Services;

/// <summary>
/// The shopping days of one plan on the week page. A toggle shows at once and is saved. A toggle made while a save runs is
/// sent after it, so the last set wins. A save that fails puts back the set the server has.
/// </summary>
public sealed class ShoppingDaysChoice(int? groupId, ShoppingDays stored, Func<WeekShoppingDays, Task<ApiOutcome>> save)
{
    private ShoppingDays _stored = stored;

    public int? GroupId { get; } = groupId;

    /// <summary>The days shown.</summary>
    public ShoppingDays Days { get; private set; } = stored;

    public bool Saving { get; private set; }

    /// <summary>The toggles so far. A read that started before a toggle holds older days than the choice.</summary>
    public int Toggles { get; private set; }

    /// <summary>True after a save failed, until the next toggle.</summary>
    public bool Failed { get; private set; }

    /// <summary>
    /// Adds or takes out <paramref name="day"/> and saves. Returns how the save ended: <see cref="ApiOutcome.Ok"/> also when
    /// a running save takes this toggle along.
    /// </summary>
    public async Task<ApiOutcome> ToggleAsync(DayOfWeek day)
    {
        Days ^= WeekTrips.Of(day);
        Toggles++;
        Failed = false;
        if (Saving)
        {
            return ApiOutcome.Ok;
        }

        Saving = true;
        var outcome = ApiOutcome.Ok;
        while (outcome == ApiOutcome.Ok && Days != _stored)
        {
            var sending = Days;
            outcome = await save(new WeekShoppingDays(GroupId, sending));
            if (outcome == ApiOutcome.Ok)
            {
                _stored = sending;
            }
            else
            {
                Days = _stored;
                Failed = true;
            }
        }

        Saving = false;
        return outcome;
    }
}
