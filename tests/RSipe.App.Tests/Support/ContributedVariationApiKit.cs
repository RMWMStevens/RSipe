using RSipe.Lib;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests.Support;

/// <summary>The sample recipe, the sample variation and the calls that the contributed variation API tests share.</summary>
internal static class ContributedVariationApiKit
{
    public static CancellationToken Token => TestContext.Current.CancellationToken;

    public static RecipeIngredientSave Typed(string name, decimal amount, Unit unit, string? section = null) =>
        new(amount, unit, null, name, "en", section, null, false);

    public static RecipeSave Satay(int version = 0, bool swapFirstTwo = false)
    {
        var chicken = Typed("chicken thigh", 600m, Unit.Gram);
        var ketjap = Typed("Ketjap manis", 3m, Unit.Tablespoon);
        return new RecipeSave(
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
                .. swapFirstTwo ? new[] { ketjap, chicken } : [chicken, ketjap],
                Typed("onion", 1m, Unit.Piece, "For the sauce"),
                Typed("salt", 1m, Unit.Pinch, "For the sauce"),
            ],
            [
                new RecipeStep("Mix the chicken thigh with the ketjap manis.", 15, true),
                new RecipeStep("Cook the rice with the onion and the salt.", 12, false),
            ],
            []);
    }

    // Tofu for the chicken thigh, the salt left out, a lime added, step 1 replaced and a step added.
    public static ContributedVariationSave Vegan(int version, string name = "Vegan") => new(
        version,
        name,
        [
            new(VariationChangeKind.Replace, 0, Typed("tofu", 400m, Unit.Gram)),
            new(VariationChangeKind.LeaveOut, 3, null),
            new(VariationChangeKind.Add, null, Typed("lime", 1m, Unit.Piece, "For the sauce")),
        ],
        [
            new("Mix the tofu with the ketjap manis.", 5, true, 0, null),
            new("Squeeze the lime over the dish.", null, false, null, 1),
        ],
        VariationCode.Vegan);

    public static Task<HttpResponseMessage> AddAsync(HttpClient client, int recipeId, ContributedVariationSave save) =>
        client.PostAsync(RecipePaths.Variations(recipeId), JsonContent.Create(save, RSipeJsonContext.Default.ContributedVariationSave), Token);

    public static Task<HttpResponseMessage> SaveAsync(HttpClient client, int recipeId, int variationId, ContributedVariationSave save) =>
        client.PutAsync(RecipePaths.Variation(recipeId, variationId), JsonContent.Create(save, RSipeJsonContext.Default.ContributedVariationSave), Token);

    public static Task<HttpResponseMessage> RateAsync(HttpClient client, int recipeId, int wouldMakeAgain, int? contributedVariationId = null, string? authorVariationName = null) =>
        client.PutAsync(RecipePaths.Rating(recipeId), JsonContent.Create(
            new RecipeRatingSave(wouldMakeAgain, ContributedVariationId: contributedVariationId, AuthorVariationName: authorVariationName),
            RSipeJsonContext.Default.RecipeRatingSave), Token);

    public static async Task<ContributedVariation> AddedAsync(HttpClient client, int recipeId, ContributedVariationSave save)
    {
        var response = await AddAsync(client, recipeId, save);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ContributedVariation, Token))!;
    }

    public static Task<RecipeDetails> GetAsync(HttpClient client, int id) => VariationApiKit.GetAsync(client, id);

    public static Task<Dictionary<string, string[]>> ErrorsAsync(HttpResponseMessage response) => VariationApiKit.ErrorsAsync(response);
}
