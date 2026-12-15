using RSipe.Lib.Groups;

namespace RSipe.Client.Services;

/// <summary>
/// Sends a call that takes who's eating. When the server says it does not know the pick (the member left the group, or
/// a picked person shares no group with them any more), the pick is fitted to the member's groups as they are now and
/// the call goes out once more. Scoped like the HttpClient it uses.
/// </summary>
public sealed class EatingCalls(EatingChoice choice, GroupApi groups)
{
    public async Task<ApiResult<T>> SendAsync<T>(Func<EatingPick?, Task<ApiResult<T>>> call)
    {
        var pick = choice.Pick;
        var result = await call(pick);
        if (result.Outcome != ApiOutcome.NotFound || pick is null || !await FitAsync(pick))
            return result;

        return await call(choice.Pick);
    }

    // True when the pick changed, so the call is worth sending again. A failed groups call leaves the pick as it is.
    private async Task<bool> FitAsync(EatingPick pick)
    {
        var mine = await groups.ListAsync();
        if (!mine.IsOk)
            return false;
        // Another call fitted it, or the member picked again, while this one was on its way.
        if (!pick.Equals(choice.Pick))
            return true;

        var fitted = pick.Fit(mine.Value!);
        if (pick.Equals(fitted))
            return false;

        choice.Fit(fitted);
        return true;
    }
}
