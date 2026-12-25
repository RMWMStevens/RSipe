using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Groups;
using RSipe.Lib.Offers;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the offers API. Every call answers with an <see cref="ApiResult{T}"/> instead of throwing. A 404 is
/// <see cref="ApiOutcome.NotFound"/>: the feature is off on the server, the recipe is not visible to the member, or
/// the member is not in the group.
/// Scoped like the HttpClient it uses.
/// </summary>
public sealed class OffersApi(HttpClient http, ILogger<OffersApi> logger, EatingCalls eating, ApiStatus status)
{
    /// <summary>The offers page: the member's pick, the chains and the recipes with an ingredient on offer.</summary>
    public Task<ApiResult<OffersPageResponse>> PageAsync() =>
        eating.SendAsync(pick => SendAsync(() => http.GetAsync(OfferPaths.Base + EatingPick.AddTo("", pick)), RSipeJsonContext.Default.OffersPageResponse));

    /// <summary>The member's pick of chains. A 404 means the feature is off.</summary>
    public Task<ApiResult<StorePick>> ReadPickAsync() =>
        SendAsync(() => http.GetAsync(OfferPaths.Stores), RSipeJsonContext.Default.StorePick);

    public Task<ApiResult<bool>> SetPickAsync(StoreChains picked) =>
        SendAsync<bool>(() => http.PutAsync(OfferPaths.Stores, JsonContent.Create(new StorePick(picked), RSipeJsonContext.Default.StorePick)), null);

    /// <summary>The offer block of one recipe, for a recipe opened from the offers page.</summary>
    public Task<ApiResult<RecipeOffersResponse>> RecipeOffersAsync(int id) =>
        SendAsync(() => http.GetAsync(OfferPaths.RecipeOffers(id)), RSipeJsonContext.Default.RecipeOffersResponse);

    /// <summary>The offer of each line of a shopping list that has one.</summary>
    public Task<ApiResult<RecipeOffersResponse>> ListAsync(OffersListRequest request) =>
        SendAsync(
            () => http.PostAsync(OfferPaths.List, JsonContent.Create(request, RSipeJsonContext.Default.OffersListRequest)),
            RSipeJsonContext.Default.RecipeOffersResponse);

    /// <summary>The week plan's offer line: the day the plan's offers end.</summary>
    public Task<ApiResult<WeekOfferLineResponse>> WeekLineAsync(int? groupId) =>
        SendAsync(() => http.GetAsync(OfferPaths.WeekLineOf(groupId)), RSipeJsonContext.Default.WeekOfferLineResponse);

    // typeInfo null: the answer has no body that matters, and Ok carries true.
    private Task<ApiResult<T>> SendAsync<T>(
        Func<Task<HttpResponseMessage>> send,
        JsonTypeInfo<T>? typeInfo) =>
        ApiCall.SendAsync(send, typeInfo, _ => Task.FromResult(new ApiResult<T>(ApiOutcome.Invalid, default, [])), logger, status);
}
