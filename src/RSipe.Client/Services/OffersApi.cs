using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Groups;
using RSipe.Lib.Offers;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the offers API. Every call answers with an <see cref="ApiResult{T}"/> instead of throwing. A 404 is
/// <see cref="ApiOutcome.NotFound"/>: the feature is off on the server, or the recipe is not visible to the member.
/// Scoped like the HttpClient it uses.
/// </summary>
public sealed class OffersApi(HttpClient http, ILogger<OffersApi> logger, EatingCalls eating, ApiStatus status)
{
    /// <summary>The offers page: the member's pick, the chains and the recipes with an ingredient on offer.</summary>
    public Task<ApiResult<OffersPageResponse>> PageAsync() =>
        eating.SendAsync(pick => SendAsync(() => http.GetAsync(OfferPaths.Base + EatingPick.AddTo("", pick)), RSipeJsonContext.Default.OffersPageResponse));

    /// <summary>The member's pick of chains. A 404 means the feature is off.</summary>
    public Task<ApiResult<StorePickResponse>> ReadPickAsync() =>
        SendAsync(() => http.GetAsync(OfferPaths.Stores), RSipeJsonContext.Default.StorePickResponse);

    public Task<ApiResult<bool>> SetPickAsync(StoreChains picked) =>
        SendAsync<bool>(() => http.PutAsync(OfferPaths.Stores, JsonContent.Create(new StorePickResponse(picked), RSipeJsonContext.Default.StorePickResponse)), null);

    /// <summary>The offer block of one recipe, for a recipe opened from the offers page.</summary>
    public Task<ApiResult<RecipeOffersResponse>> RecipeOffersAsync(int id) =>
        SendAsync(() => http.GetAsync(OfferPaths.RecipeOffers(id)), RSipeJsonContext.Default.RecipeOffersResponse);

    // typeInfo null: the answer has no body that matters, and Ok carries true.
    private Task<ApiResult<T>> SendAsync<T>(
        Func<Task<HttpResponseMessage>> send,
        JsonTypeInfo<T>? typeInfo) =>
        ApiCall.SendAsync(send, typeInfo, _ => Task.FromResult(new ApiResult<T>(ApiOutcome.Invalid, default, [])), logger, status);
}
