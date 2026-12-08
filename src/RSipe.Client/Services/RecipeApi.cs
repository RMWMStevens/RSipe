using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the recipe API. Every call answers with an <see cref="ApiResult{T}"/> instead of throwing,
/// so a page can show the right text for each outcome. Scoped like the HttpClient it uses.
/// </summary>
public sealed class RecipeApi(HttpClient http, ILogger<RecipeApi> logger)
{
    public Task<ApiResult<RecipeSummary[]>> ListAsync() =>
        SendAsync(() => http.GetAsync(RecipePaths.Recipes), RSipeJsonContext.Default.RecipeSummaryArray);

    public Task<ApiResult<RecipeDetails>> GetAsync(int id) =>
        SendAsync(() => http.GetAsync(RecipePaths.Recipe(id)), RSipeJsonContext.Default.RecipeDetails);

    public Task<ApiResult<RecipeDetails>> CreateAsync(RecipeSave recipe) =>
        SendAsync(() => http.PostAsync(RecipePaths.Recipes, JsonContent.Create(recipe, RSipeJsonContext.Default.RecipeSave)), RSipeJsonContext.Default.RecipeDetails);

    public Task<ApiResult<RecipeDetails>> SaveAsync(int id, RecipeSave recipe) =>
        SendAsync(() => http.PutAsync(RecipePaths.Recipe(id), JsonContent.Create(recipe, RSipeJsonContext.Default.RecipeSave)), RSipeJsonContext.Default.RecipeDetails);

    public Task<ApiResult<RecipeDetails>> PublishAsync(int id) =>
        SendAsync(() => http.PostAsync(RecipePaths.Publish(id), content: null), RSipeJsonContext.Default.RecipeDetails);

    public Task<ApiResult<bool>> DeleteAsync(int id) => SendAsync<bool>(() => http.DeleteAsync(RecipePaths.Recipe(id)), typeInfo: null);

    /// <summary>The catalogue for the ingredient picker, with what other members added.</summary>
    public Task<ApiResult<IngredientName[]>> IngredientsAsync() =>
        SendAsync(() => http.GetAsync(RecipePaths.Ingredients), RSipeJsonContext.Default.IngredientNameArray);

    // typeInfo null: the answer has no body, and Ok carries true.
    private async Task<ApiResult<T>> SendAsync<T>(Func<Task<HttpResponseMessage>> send, JsonTypeInfo<T>? typeInfo)
    {
        try
        {
            using var response = await send();
            switch (response.StatusCode)
            {
                case HttpStatusCode.OK or HttpStatusCode.Created or HttpStatusCode.NoContent:
                    if (typeInfo is null)
                        return new(ApiOutcome.Ok, (T)(object)true, []);
                    var value = await response.Content.ReadFromJsonAsync(typeInfo);
                    return value is null ? Failed<T>() : new(ApiOutcome.Ok, value, []);
                case HttpStatusCode.BadRequest:
                    return new(ApiOutcome.Invalid, default, await ReadErrorsAsync(response));
                case HttpStatusCode.Unauthorized:
                    return new(ApiOutcome.SignedOut, default, []);
                case HttpStatusCode.Forbidden:
                    return new(ApiOutcome.NotYours, default, []);
                case HttpStatusCode.NotFound:
                    return new(ApiOutcome.NotFound, default, []);
                case HttpStatusCode.Conflict:
                    return new(ApiOutcome.Stale, default, []);
                default:
                    logger.LogWarning("The recipe API answered {StatusCode}", (int)response.StatusCode);
                    return Failed<T>();
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException)
        {
            logger.LogWarning(exception, "The recipe API could not be reached");
            return Failed<T>();
        }
    }

    private static ApiResult<T> Failed<T>() => new(ApiOutcome.Failed, default, []);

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
