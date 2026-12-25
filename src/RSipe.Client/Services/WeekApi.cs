using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Week;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the week plan API. Every call answers with an <see cref="ApiResult{T}"/> instead of throwing. A 404 is
/// <see cref="ApiOutcome.NotFound"/>: no such meal, or a plan the member is not in. A 400 is <see cref="ApiOutcome.Invalid"/>:
/// a field that breaks a rule, or a recipe that is not published. A 409 is <see cref="ApiOutcome.Conflict"/>: the plan is
/// full, or (a new meal, with the meal that is there as the value) the recipe is on the plan on that day already. Scoped like
/// the ApiClient it uses.
/// </summary>
public sealed class WeekApi(ApiClient http, ILogger<WeekApi> logger, ApiStatus status)
{
    /// <summary>The meals of a group's plan, or of the member's own with a null <paramref name="groupId"/>, that cover a day from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public Task<ApiResult<WeekMeal[]>> ListAsync(int? groupId, DateOnly from, DateOnly to) =>
        SendAsync(() => http.GetAsync(WeekPaths.Range(groupId, from, to)), RSipeJsonContext.Default.WeekMealArray);

    /// <summary>
    /// Puts a meal on a plan. A 409 with a meal in its body means the plan has the recipe on that day already: the result is
    /// <see cref="ApiOutcome.Conflict"/> with that meal as its value. A 409 with no meal means the plan is full.
    /// </summary>
    public Task<ApiResult<WeekMeal>> CreateAsync(WeekMealRequest request) =>
        SendAsync(
            () => http.PostAsync(WeekPaths.Meals, request, RSipeJsonContext.Default.WeekMealRequest),
            RSipeJsonContext.Default.WeekMeal,
            ReadPlanned);

    public Task<ApiResult<WeekMeal>> UpdateAsync(int id, WeekMealRequest request) =>
        SendAsync(() => http.PutAsync(WeekPaths.Meal(id), request, RSipeJsonContext.Default.WeekMealRequest), RSipeJsonContext.Default.WeekMeal);

    /// <summary>One meal, also with its guest rules; NotFound when it is gone or the member may not read its plan.</summary>
    public Task<ApiResult<WeekMeal>> MealAsync(int id) =>
        SendAsync(() => http.GetAsync(WeekPaths.Meal(id)), RSipeJsonContext.Default.WeekMeal);

    public Task<ApiResult<bool>> DeleteAsync(int id) => SendAsync<bool>(() => http.DeleteAsync(WeekPaths.Meal(id)), null);

    /// <summary>Raised with the removed meal once <see cref="RestoreAsync"/> has put it back, so an open week page reads again.</summary>
    public event Action<WeekMeal>? Restored;

    /// <summary>
    /// Undo of a removed meal: plans it again. Ok also when the plan has the recipe on that day already. Every other outcome
    /// is the one of <see cref="CreateAsync"/>. <paramref name="onNewId"/> gets the meal's id from before and the one it has now.
    /// </summary>
    public async Task<ApiOutcome> RestoreAsync(WeekMeal meal, Action<int, int>? onNewId = null)
    {
        var result = await CreateAsync(new WeekMealRequest(meal.GroupId, meal.RecipeId, meal.Day, meal.Days, meal.People, meal.Servings, meal.FrozenIngredientIds, meal.Guests));
        if (result.Outcome == ApiOutcome.Ok || result is { Outcome: ApiOutcome.Conflict, Value: not null })
        {
            if (result.Value is { } planned)
            {
                onNewId?.Invoke(meal.Id, planned.Id);
            }

            Restored?.Invoke(meal);
            return ApiOutcome.Ok;
        }

        return result.Outcome;
    }

    /// <summary>The shopping days of a group's plan, or of the member's own with a null <paramref name="groupId"/>.</summary>
    public Task<ApiResult<WeekShoppingDays>> ShoppingDaysAsync(int? groupId) =>
        SendAsync(() => http.GetAsync(WeekPaths.ShoppingDaysOf(groupId)), RSipeJsonContext.Default.WeekShoppingDays);

    public Task<ApiResult<bool>> SetShoppingDaysAsync(WeekShoppingDays days) =>
        SendAsync<bool>(() => http.PutAsync(WeekPaths.ShoppingDays, days, RSipeJsonContext.Default.WeekShoppingDays), null);

    // The meal of a "planned already" 409 is JSON; the full plan's 409 is a problem body (application/problem+json).
    private static ApiResult<WeekMeal> ReadPlanned(ApiAnswer answer)
    {
        if (answer.MediaType != "application/json")
        {
            return new(ApiOutcome.Conflict, default, []);
        }

        // A body that does not read throws a JsonException, which ApiCall.SendAsync logs and turns into Failed.
        return new(ApiOutcome.Conflict, answer.Read(RSipeJsonContext.Default.WeekMeal), []);
    }

    // typeInfo null: the answer has no body that matters, and Ok carries true.
    private Task<ApiResult<T>> SendAsync<T>(
        Func<Task<ApiAnswer>> send,
        JsonTypeInfo<T>? typeInfo,
        Func<ApiAnswer, ApiResult<T>>? readConflict = null) =>
        ApiCall.SendAsync(send, typeInfo, _ => new ApiResult<T>(ApiOutcome.Invalid, default, []), logger, status, readConflict);
}
