using System.Text.Json;
using RSipe.Lib;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests.Support;

/// <summary>The recipe calls and the sample recipe with variations that the variation API tests share.</summary>
internal static class VariationApiKit
{
    public static CancellationToken Token => TestContext.Current.CancellationToken;

    public static RecipeIngredientSave Typed(string name, decimal amount, Unit unit, string? section = null) =>
        new(amount, unit, null, name, "en", section, null, false);

    // "Vegan": tofu for the chicken thigh, the salt left out, a lime added, step 1 replaced and a step added.
    public static RecipeVariationSave Vegan(string step = "Squeeze the lime over the dish.") => new(
        "Vegan",
        [
            new(VariationChangeKind.Replace, 0, Typed("tofu", 400m, Unit.Gram)),
            new(VariationChangeKind.LeaveOut, 3, null),
            new(VariationChangeKind.Add, null, Typed("lime", 1m, Unit.Piece, "For the sauce")),
        ],
        [
            new("Mix the tofu with the ketjap manis.", 5, true, 0, null),
            new(step, null, false, null, 1),
        ],
        VariationCode.Vegan);

    public static RecipeSave Satay(int version = 0, params RecipeVariationSave[] variations) => new(
        "Chicken satay with rice",
        null,
        RecipeTypes.Dinner,
        4,
        YieldUnit.People,
        40,
        StepLayout.PrepFirst,
        SourceKind.Own,
        null,
        null,
        null,
        version,
        [
            Typed("chicken thigh", 600m, Unit.Gram),
            Typed("Ketjap manis", 3m, Unit.Tablespoon),
            Typed("onion", 1m, Unit.Piece, "For the sauce"),
            Typed("salt", 1m, Unit.Pinch, "For the sauce"),
        ],
        [
            new RecipeStep("Mix the chicken thigh with the ketjap manis.", 15, true),
            new RecipeStep("Cook the rice with the onion and the salt.", 12, false),
        ],
        variations);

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

    public static async Task<RecipeDetails> GetAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipe(id), RSipeJsonContext.Default.RecipeDetails, Token))!;

    public static async Task<Dictionary<string, string[]>> ErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        return body.GetProperty("errors").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.EnumerateArray().Select(v => v.GetString()!).ToArray());
    }
}
