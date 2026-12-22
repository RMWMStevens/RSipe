using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Ingredients;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the admin's ingredient API. Every call answers with an <see cref="ApiResult{T}"/> instead of throwing. A refused call is
/// <see cref="ApiOutcome.Invalid"/> with the broken rules by field. Scoped like the HttpClient it uses.
/// </summary>
/// <remarks>An add, a change and a removal drop the ingredient list in memory (<see cref="KeptIngredients.DropAfterAsync"/>).</remarks>
public sealed class IngredientAdminApi(HttpClient http, ILogger<IngredientAdminApi> logger, ApiStatus status, KeptIngredients kept)
{
    /// <summary>Every ingredient with its use count, the unchecked ones first.</summary>
    public Task<ApiResult<AdminIngredient[]>> ListAsync() =>
        SendAsync(() => http.GetAsync(IngredientAdminPaths.Ingredients), RSipeJsonContext.Default.AdminIngredientArray);

    /// <summary>The NEVO foods whose name holds the text, best matches first. The table stays on the server.</summary>
    public Task<ApiResult<NevoFoodInfo[]>> SearchNevoAsync(string query) =>
        SendAsync(() => http.GetAsync(IngredientAdminPaths.NevoSearch(query)), RSipeJsonContext.Default.NevoFoodInfoArray);

    /// <summary>What uses the ingredient, for the question before a remove.</summary>
    public Task<ApiResult<IngredientUsage>> UsageAsync(int id) =>
        SendAsync(() => http.GetAsync(IngredientAdminPaths.Usage(id)), RSipeJsonContext.Default.IngredientUsage);

    public Task<ApiResult<AdminIngredient>> AddAsync(IngredientAdminSave save) => kept.DropAfterAsync(
        SendAsync(() => http.PostAsync(IngredientAdminPaths.Ingredients, JsonContent.Create(save, RSipeJsonContext.Default.IngredientAdminSave)), RSipeJsonContext.Default.AdminIngredient));

    public Task<ApiResult<AdminIngredient>> ChangeAsync(int id, IngredientAdminSave save) => kept.DropAfterAsync(
        SendAsync(() => http.PutAsync(IngredientAdminPaths.Ingredient(id), JsonContent.Create(save, RSipeJsonContext.Default.IngredientAdminSave)), RSipeJsonContext.Default.AdminIngredient));

    /// <summary>Removes the ingredient. When something uses it, <paramref name="replaceWith"/> names the ingredient that takes its place.</summary>
    public Task<ApiResult<bool>> RemoveAsync(int id, int? replaceWith) => kept.DropAfterAsync(
        SendAsync<bool>(() => http.DeleteAsync(IngredientAdminPaths.Remove(id, replaceWith)), null));

    // typeInfo null: the answer has no body that matters, and Ok carries true.
    private Task<ApiResult<T>> SendAsync<T>(Func<Task<HttpResponseMessage>> send, JsonTypeInfo<T>? typeInfo) =>
        ApiCall.SendAsync(send, typeInfo, async response => new ApiResult<T>(ApiOutcome.Invalid, default, await ApiCall.ReadErrorsAsync(response)), logger, status);
}
