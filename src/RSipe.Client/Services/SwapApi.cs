using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Swaps;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the swaps API. Every call answers with an <see cref="ApiResult{T}"/> instead of throwing. A refused save is
/// <see cref="ApiOutcome.Invalid"/>. Scoped like the ApiClient it uses.
/// </summary>
public sealed class SwapApi(ApiClient http, ILogger<SwapApi> logger, ApiStatus status, KeptIngredients kept)
{
    /// <summary>Every swap of the catalogue: for each ingredient in its order.</summary>
    public Task<ApiResult<CatalogueSwap[]>> ListAsync() =>
        SendAsync(() => http.GetAsync(SwapPaths.Swaps), RSipeJsonContext.Default.CatalogueSwapArray);

    public Task<ApiResult<CatalogueSwap>> AddAsync(SwapSave save) =>
        // A refused save can name a removed ingredient, so the list is asked again.
        kept.DropAfterAsync(SendAsync(() => http.PostAsync(SwapPaths.Swaps, save, RSipeJsonContext.Default.SwapSave), RSipeJsonContext.Default.CatalogueSwap));

    public Task<ApiResult<CatalogueSwap>> ChangeAsync(int id, SwapChange change) =>
        SendAsync(() => http.PutAsync(SwapPaths.Swap(id), change, RSipeJsonContext.Default.SwapChange), RSipeJsonContext.Default.CatalogueSwap);

    public Task<ApiResult<bool>> RemoveAsync(int id) => SendAsync<bool>(() => http.DeleteAsync(SwapPaths.Swap(id)), null);

    public Task<ApiResult<bool>> MoveAsync(int id, bool up) => SendAsync<bool>(() => http.PostAsync(SwapPaths.Move(id, up)), null);

    // typeInfo null: the answer has no body that matters, and Ok carries true.
    private Task<ApiResult<T>> SendAsync<T>(Func<Task<ApiAnswer>> send, JsonTypeInfo<T>? typeInfo) =>
        ApiCall.SendAsync(send, typeInfo, _ => new ApiResult<T>(ApiOutcome.Invalid, default, []), logger, status);
}
