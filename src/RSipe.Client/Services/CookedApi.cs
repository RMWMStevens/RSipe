using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the cooked API: the people a member can mark on a recipe, a save of who ate it on which day, and the undo
/// of a save. Every call answers with an <see cref="ApiResult{T}"/> instead of throwing. Scoped like the HttpClient
/// it uses. Docs: docs/features/cooked-meals.md.
/// </summary>
public sealed class CookedApi(HttpClient http, ILogger<CookedApi> logger, EatingCalls eating, ApiStatus status)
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
        SendAsync(() => http.PutAsync(RecipePaths.Cooked(id), JsonContent.Create(save, RSipeJsonContext.Default.CookedSave)), RSipeJsonContext.Default.CookedSaved);

    /// <summary>Raised once <see cref="UndoAsync"/> has removed rows, so an open week page reads again: the message
    /// with Undo stays across pages.</summary>
    public event Action? Undone;

    /// <summary>Removes the rows of an earlier save, for Undo.</summary>
    public async Task<ApiResult<bool>> UndoAsync(int id, IReadOnlyList<int> rows)
    {
        var result = await SendAsync<bool>(() => http.DeleteAsync(RecipePaths.Cooked(id) + "?rows=" + string.Join(',', rows)), typeInfo: null);
        if (result.Outcome == ApiOutcome.Ok)
        {
            Undone?.Invoke();
        }

        return result;
    }

    private Task<ApiResult<T>> SendAsync<T>(Func<Task<HttpResponseMessage>> send, JsonTypeInfo<T>? typeInfo) =>
        ApiCall.SendAsync(send, typeInfo, async response => new ApiResult<T>(ApiOutcome.Invalid, default, await ApiCall.ReadErrorsAsync(response)), logger, status);
}
