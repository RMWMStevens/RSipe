using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Week;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the week plan API. Every call answers with an <see cref="ApiResult{T}"/> instead of throwing. A 404 is
/// <see cref="ApiOutcome.NotFound"/>: no such meal, or a plan the member is not in. A 400 is <see cref="ApiOutcome.Invalid"/>:
/// a field that breaks a rule, or a recipe that is not published. A 409 is <see cref="ApiOutcome.Conflict"/>: the plan is
/// full. Scoped like the HttpClient it uses.
/// </summary>
public sealed class WeekApi(HttpClient http, ILogger<WeekApi> logger)
{
    /// <summary>The meals of a group's plan, or of the member's own with a null <paramref name="groupId"/>, that cover a day from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public Task<ApiResult<WeekMeal[]>> ListAsync(int? groupId, DateOnly from, DateOnly to) =>
        SendAsync(() => http.GetAsync(WeekPaths.Range(groupId, from, to)), RSipeJsonContext.Default.WeekMealArray);

    public Task<ApiResult<WeekMeal>> CreateAsync(WeekMealRequest request) =>
        SendAsync(() => http.PostAsync(WeekPaths.Meals, JsonContent.Create(request, RSipeJsonContext.Default.WeekMealRequest)), RSipeJsonContext.Default.WeekMeal);

    public Task<ApiResult<WeekMeal>> UpdateAsync(int id, WeekMealRequest request) =>
        SendAsync(() => http.PutAsync(WeekPaths.Meal(id), JsonContent.Create(request, RSipeJsonContext.Default.WeekMealRequest)), RSipeJsonContext.Default.WeekMeal);

    public Task<ApiResult<bool>> DeleteAsync(int id) => SendAsync<bool>(() => http.DeleteAsync(WeekPaths.Meal(id)), null);

    /// <summary>The shopping days of a group's plan, or of the member's own with a null <paramref name="groupId"/>.</summary>
    public Task<ApiResult<WeekShoppingDays>> ShoppingDaysAsync(int? groupId) =>
        SendAsync(() => http.GetAsync(WeekPaths.ShoppingDaysOf(groupId)), RSipeJsonContext.Default.WeekShoppingDays);

    public Task<ApiResult<bool>> SetShoppingDaysAsync(WeekShoppingDays days) =>
        SendAsync<bool>(() => http.PutAsync(WeekPaths.ShoppingDays, JsonContent.Create(days, RSipeJsonContext.Default.WeekShoppingDays)), null);

    // typeInfo null: the answer has no body that matters, and Ok carries true.
    private Task<ApiResult<T>> SendAsync<T>(Func<Task<HttpResponseMessage>> send, JsonTypeInfo<T>? typeInfo) =>
        ApiCall.SendAsync(send, typeInfo, _ => Task.FromResult(new ApiResult<T>(ApiOutcome.Invalid, default, [])), logger);
}
