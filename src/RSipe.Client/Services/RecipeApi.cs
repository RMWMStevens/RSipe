using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using RSipe.Lib.Sharing;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the recipe API. Every call answers with an <see cref="ApiResult{T}"/> instead of throwing,
/// so a page can show the right text for each outcome. Scoped like the HttpClient it uses.
/// </summary>
public sealed class RecipeApi(HttpClient http, ILogger<RecipeApi> logger)
{
    /// <summary>The recipe list, or the recipes <paramref name="query"/> asks for.</summary>
    public Task<ApiResult<RecipeSummary[]>> ListAsync(RecipeQuery? query = null) =>
        SendAsync(() => http.GetAsync(RecipePaths.Recipes + query?.ToQueryString()), RSipeJsonContext.Default.RecipeSummaryArray);

    /// <summary>The members the "whose recipes" filter offers.</summary>
    public Task<ApiResult<Cook[]>> CooksAsync() =>
        SendAsync(() => http.GetAsync(RecipePaths.Cooks), RSipeJsonContext.Default.CookArray);

    public Task<ApiResult<RecipeDetails>> GetAsync(int id) =>
        SendAsync(() => http.GetAsync(RecipePaths.Recipe(id)), RSipeJsonContext.Default.RecipeDetails);

    public Task<ApiResult<RecipeDetails>> CreateAsync(RecipeSave recipe) =>
        SendAsync(() => http.PostAsync(RecipePaths.Recipes, JsonContent.Create(recipe, RSipeJsonContext.Default.RecipeSave)), RSipeJsonContext.Default.RecipeDetails);

    public Task<ApiResult<RecipeDetails>> SaveAsync(int id, RecipeSave recipe) =>
        SendAsync(() => http.PutAsync(RecipePaths.Recipe(id), JsonContent.Create(recipe, RSipeJsonContext.Default.RecipeSave)), RSipeJsonContext.Default.RecipeDetails);

    public Task<ApiResult<RecipeDetails>> PublishAsync(int id) =>
        SendAsync(() => http.PostAsync(RecipePaths.Publish(id), content: null), RSipeJsonContext.Default.RecipeDetails);

    public Task<ApiResult<bool>> DeleteAsync(int id) => SendAsync<bool>(() => http.DeleteAsync(RecipePaths.Recipe(id)), typeInfo: null);

    /// <summary>The caller's own contributed variations, for the Account page.</summary>
    public Task<ApiResult<MyVariation[]>> MyVariationsAsync() =>
        SendAsync(() => http.GetAsync(RecipePaths.MyVariations), RSipeJsonContext.Default.MyVariationArray);

    public Task<ApiResult<ContributedVariation>> AddVariationAsync(int recipeId, ContributedVariationSave variation) =>
        SendAsync(() => http.PostAsync(RecipePaths.Variations(recipeId), JsonContent.Create(variation, RSipeJsonContext.Default.ContributedVariationSave)), RSipeJsonContext.Default.ContributedVariation);

    public Task<ApiResult<ContributedVariation>> SaveVariationAsync(int recipeId, int variationId, ContributedVariationSave variation) =>
        SendAsync(() => http.PutAsync(RecipePaths.Variation(recipeId, variationId), JsonContent.Create(variation, RSipeJsonContext.Default.ContributedVariationSave)), RSipeJsonContext.Default.ContributedVariation);

    public Task<ApiResult<bool>> RemoveVariationAsync(int recipeId, int variationId) =>
        SendAsync<bool>(() => http.DeleteAsync(RecipePaths.Variation(recipeId, variationId)), typeInfo: null);

    /// <summary>The recipe's share link; the outcome is NotFound when it has none.</summary>
    public Task<ApiResult<ShareLinkInfo>> GetShareAsync(int id) =>
        SendAsync(() => http.GetAsync(SharePaths.Share(id)), RSipeJsonContext.Default.ShareLinkInfo);

    /// <summary>Makes the recipe's share link, or returns the one it has.</summary>
    public Task<ApiResult<ShareLinkInfo>> MakeShareAsync(int id, bool showAuthor) =>
        SendAsync(() => http.PostAsync(SharePaths.Share(id), JsonContent.Create(new ShareLinkRequest(showAuthor), RSipeJsonContext.Default.ShareLinkRequest)), RSipeJsonContext.Default.ShareLinkInfo);

    public Task<ApiResult<ShareLinkInfo>> SetShareAuthorAsync(int id, bool showAuthor) =>
        SendAsync(() => http.PutAsync(SharePaths.Share(id), JsonContent.Create(new ShareLinkRequest(showAuthor), RSipeJsonContext.Default.ShareLinkRequest)), RSipeJsonContext.Default.ShareLinkInfo);

    /// <summary>Gives the share link a new code; the old one stops.</summary>
    public Task<ApiResult<ShareLinkInfo>> RenewShareAsync(int id) =>
        SendAsync(() => http.PostAsync(SharePaths.Renew(id), content: null), RSipeJsonContext.Default.ShareLinkInfo);

    public Task<ApiResult<bool>> StopShareAsync(int id) => SendAsync<bool>(() => http.DeleteAsync(SharePaths.Share(id)), typeInfo: null);

    /// <summary>The catalogue for the ingredient picker, with what other members added.</summary>
    public Task<ApiResult<IngredientName[]>> IngredientsAsync() =>
        SendAsync(() => http.GetAsync(RecipePaths.Ingredients), RSipeJsonContext.Default.IngredientNameArray);

    // typeInfo null: the answer has no body, and Ok carries true.
    private Task<ApiResult<T>> SendAsync<T>(Func<Task<HttpResponseMessage>> send, JsonTypeInfo<T>? typeInfo) =>
        ApiCall.SendAsync(send, typeInfo, async response => new ApiResult<T>(ApiOutcome.Invalid, default, await ReadErrorsAsync(response)), logger);

    private static async Task<IReadOnlyList<RuleError>> ReadErrorsAsync(HttpResponseMessage response)
    {
        try
        {
            var body = await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ValidationProblemBody);
            return body?.Errors is null
                ? []
                : body.Errors
                    .SelectMany(pair => pair.Value.Select(rule => (Field: pair.Key, Rule: rule)))
                    .Select(error => new RuleError(error.Field, Enum.TryParse<RecipeRule>(error.Rule, out var rule) ? rule : RecipeRule.UnknownValue))
                    .ToArray();
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
