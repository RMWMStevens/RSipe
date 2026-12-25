using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.AtHome;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the cooked API: the people a member can mark on a recipe, a save of who ate it on which day, and the undo
/// of a save. Every call answers with an <see cref="ApiResult{T}"/> instead of throwing. Scoped like the ApiClient
/// it uses. Docs: docs/features/cooked-meals.md.
/// </summary>
public sealed class CookedApi(ApiClient http, ILogger<CookedApi> logger, EatingCalls eating, ApiStatus status)
{
    /// <summary>The people the caller can mark on the recipe, for the member's own "Who's eating" pick (null is the
    /// default group). A pick the server does not know any more is fitted to the member's groups and tried once more,
    /// as every call that takes this pick does (<see cref="EatingCalls"/>).</summary>
    public Task<ApiResult<CookedPerson[]>> PeopleAsync(int id) =>
        eating.SendAsync(pick => SendAsync(() => http.GetAsync(RecipePaths.Cooked(id) + EatingPick.AddTo("", pick)), RSipeJsonContext.Default.CookedPersonArray));

    /// <summary>The people of a planned meal's own pick (the plan's people), sent as they are: no fitting, the plan's
    /// pick is not the member's.</summary>
    public Task<ApiResult<CookedPerson[]>> PeopleForPlanAsync(int id, EatingPick pick) =>
        SendAsync(() => http.GetAsync(RecipePaths.Cooked(id) + EatingPick.AddTo("", pick)), RSipeJsonContext.Default.CookedPersonArray);

    /// <summary>Marks the recipe as cooked for the people of <paramref name="save"/>, on its day.</summary>
    public Task<ApiResult<CookedSaved>> SaveAsync(int id, CookedSave save) =>
        SendAsync(() => http.PutAsync(RecipePaths.Cooked(id), save, RSipeJsonContext.Default.CookedSave), RSipeJsonContext.Default.CookedSaved);

    /// <summary>Raised once <see cref="UndoAsync"/> has removed rows, so an open week page reads again: the message
    /// with Undo stays across pages.</summary>
    public event Action? Undone;

    /// <summary>The At home list and the marked days, for the sheet's "Used from At home" part.</summary>
    public Task<ApiResult<CookedAtHome>> AtHomeAsync(int id) =>
        SendAsync(() => http.GetAsync(AtHomePaths.CookedFor(id)), RSipeJsonContext.Default.CookedAtHome);

    /// <summary>Removes the rows of an earlier save, for Undo, and puts back what it took off At home
    /// (<paramref name="taken"/>). NotFound: the rows are gone, and the server does not hold what was taken.</summary>
    public async Task<ApiResult<bool>> UndoAsync(int id, IReadOnlyList<int> rows, Guid? taken = null)
    {
        var path = RecipePaths.Cooked(id) + "?rows=" + string.Join(',', rows) + (taken is { } held ? $"&taken={held}" : "");
        var result = await SendAsync<bool>(() => http.DeleteAsync(path), typeInfo: null);
        if (result.Outcome is ApiOutcome.Ok or ApiOutcome.NotFound)
        {
            Undone?.Invoke();
        }

        return result;
    }

    private Task<ApiResult<T>> SendAsync<T>(Func<Task<ApiAnswer>> send, JsonTypeInfo<T>? typeInfo) =>
        ApiCall.SendAsync(send, typeInfo, answer => new ApiResult<T>(ApiOutcome.Invalid, default, ApiCall.ReadErrors(answer)), logger, status);
}
