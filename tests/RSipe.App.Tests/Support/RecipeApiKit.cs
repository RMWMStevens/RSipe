using System.Text.Json;
using RSipe.Lib;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests.Support;

/// <summary>The recipe calls and the sample recipes that the recipe API tests share.</summary>
internal static class RecipeApiKit
{
    public static CancellationToken Token => TestContext.Current.CancellationToken;

    // The satay recipe of the mockup. All four ingredients are in the seed list, named in either language.
    public static RecipeSave Satay(int version = 0) => new(
        "Chicken satay with rice",
        "Sweet and spicy chicken with a quick peanut sauce.",
        RecipeTypes.Dinner,
        4,
        YieldUnit.People,
        40,
        StepLayout.PrepFirst,
        SourceKind.Website,
        "Satay Corner",
        null,
        "https://example.com/satay",
        version,
        [
            new RecipeIngredientSave(600m, Unit.Gram, null, "chicken thigh", "en", null, "in cubes", false),
            new RecipeIngredientSave(3m, Unit.Tablespoon, null, "Ketjap manis", "nl", null, null, false),
            new RecipeIngredientSave(1m, Unit.Piece, null, "onion", "en", "For the sauce", "finely chopped", false),
            new RecipeIngredientSave(null, Unit.None, null, "salt", "en", "For the sauce", "to taste", false),
        ],
        [
            new RecipeStep("Mix the chicken thigh with the ketjap manis.", 15, true),
            new RecipeStep("Cook the rice with the onion and the salt.", 12, false),
        ]);

    public static RecipeSave Draft(string name) => new(
        name, null, RecipeTypes.None, 2, YieldUnit.People, null, StepLayout.OneList, SourceKind.Own, null, null, null, 0, [], []);

    public static async Task<RecipeDetails> CreateAsync(HttpClient client, RecipeSave save)
    {
        var response = await client.PostAsync(RecipePaths.Recipes, JsonContent.Create(save, RSipeJsonContext.Default.RecipeSave), Token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
    }

    public static Task<HttpResponseMessage> PutAsync(HttpClient client, int id, RecipeSave save) =>
        client.PutAsync(RecipePaths.Recipe(id), JsonContent.Create(save, RSipeJsonContext.Default.RecipeSave), Token);

    public static Task<HttpResponseMessage> PublishAsync(HttpClient client, int id) =>
        client.PostAsync(RecipePaths.Publish(id), content: null, Token);

    public static async Task<RecipeSummary[]> ListAsync(HttpClient client) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipes, RSipeJsonContext.Default.RecipeSummaryArray, Token))!;

    public static async Task<IngredientName[]> IngredientsAsync(HttpClient client) =>
        (await client.GetFromJsonAsync(RecipePaths.Ingredients, RSipeJsonContext.Default.IngredientNameArray, Token))!;

    public static Task<HttpResponseMessage> DeleteAsync(HttpClient client, int id) =>
        client.DeleteAsync(new Uri(RecipePaths.Recipe(id), UriKind.Relative), Token);

    public static async Task<Dictionary<string, string[]>> ErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        return body.GetProperty("errors").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.EnumerateArray().Select(v => v.GetString()!).ToArray());
    }
}
