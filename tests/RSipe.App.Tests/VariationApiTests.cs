using System.Text.Json;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

public sealed class VariationApiTests : IAsyncLifetime
{
    private const string Cook = "Test cook";
    private const string OtherCook = "Other cook";

    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _factory.MigrateDatabaseAsync(Token);

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    private static RecipeIngredientSave Typed(string name, decimal amount, Unit unit, string? section = null) =>
        new(amount, unit, null, name, "en", section, null, false);

    // "Vegan": tofu for the chicken thigh, the salt left out, a lime added, step 1 replaced and a step added.
    private static RecipeVariationSave Vegan(string step = "Squeeze the lime over the dish.") => new(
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

    private static RecipeSave Satay(int version = 0, params RecipeVariationSave[] variations) => new(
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

    private static async Task<RecipeDetails> CreateAsync(HttpClient client, RecipeSave save)
    {
        var response = await client.PostAsync(RecipePaths.Recipes, JsonContent.Create(save, RSipeJsonContext.Default.RecipeSave), Token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
    }

    private static Task<HttpResponseMessage> PutAsync(HttpClient client, int id, RecipeSave save) =>
        client.PutAsync(RecipePaths.Recipe(id), JsonContent.Create(save, RSipeJsonContext.Default.RecipeSave), Token);

    private static Task<HttpResponseMessage> PublishAsync(HttpClient client, int id) =>
        client.PostAsync(RecipePaths.Publish(id), content: null, Token);

    private static async Task<RecipeDetails> GetAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipe(id), RSipeJsonContext.Default.RecipeDetails, Token))!;

    private static async Task<Dictionary<string, string[]>> ErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        return body.GetProperty("errors").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.EnumerateArray().Select(v => v.GetString()!).ToArray());
    }

    [Fact]
    public async Task Create_ReturnsTheVariationsInOrderWithChangesAndSteps()
    {
        var spicy = new RecipeVariationSave("Spicy", [new(VariationChangeKind.Add, null, Typed("lime", 2m, Unit.Piece))], [], VariationCode.Spicy);

        var created = await CreateAsync(_factory.CreateClientFor(Cook), Satay(0, Vegan(), spicy));

        Assert.Equal(["Vegan", "Spicy"], created.Variations.Select(variation => variation.Name));
        Assert.Equal([VariationCode.Vegan, VariationCode.Spicy], created.Variations.Select(variation => variation.Code));
        var vegan = created.Variations[0];
        Assert.Equal([VariationChangeKind.Replace, VariationChangeKind.LeaveOut, VariationChangeKind.Add], vegan.Changes.Select(change => change.Kind));
        Assert.Equal([0, 3, null], vegan.Changes.Select(change => change.FromLine));
        Assert.Equal("tofu", vegan.Changes[0].To!.Ingredient.NameEn, ignoreCase: true);
        Assert.Equal((400m, Unit.Gram), (vegan.Changes[0].To!.Amount, vegan.Changes[0].To!.Unit));
        Assert.Null(vegan.Changes[1].To);
        Assert.Equal("For the sauce", vegan.Changes[2].To!.Section);
        Assert.Equal(new RecipeVariationStep("Mix the tofu with the ketjap manis.", 5, true, 0, null), vegan.Steps[0]);
        Assert.Equal(new RecipeVariationStep("Squeeze the lime over the dish.", null, false, null, 1), vegan.Steps[1]);
        Assert.Equal(2m, created.Variations[1].Changes[0].To!.Amount);
    }

    [Fact]
    public async Task Create_ACodeNotInTheList_IsRefusedWithTheField()
    {
        var json = JsonSerializer.Serialize(Satay(0, Vegan()), RSipeJsonContext.Default.RecipeSave).Replace("\"code\":\"Vegan\"", "\"code\":99", StringComparison.Ordinal);
        Assert.Contains("\"code\":99", json, StringComparison.Ordinal);

        var response = await _factory.CreateClientFor(Cook).PostAsync(RecipePaths.Recipes, new StringContent(json, System.Text.Encoding.UTF8, "application/json"), Token);

        Assert.Contains("variations[0].code", (await ErrorsAsync(response)).Keys);
    }

    [Fact]
    public async Task Create_ASeededAndANewIngredient_GiveTheirDietOrNull()
    {
        var withNew = Satay(0) with
        {
            Ingredients = [Typed("onion", 1m, Unit.Piece), Typed("zwarte knoflook", 1m, Unit.Piece)],
            Steps = [new RecipeStep("Fry the onion and the zwarte knoflook.", null, false)],
        };

        var created = await CreateAsync(_factory.CreateClientFor(Cook), withNew);

        Assert.Equal([RSipe.Lib.Ingredients.DietLevel.Vegan, null], created.Ingredients.Select(line => line.Ingredient.Diet));
    }

    [Fact]
    public async Task Ingredients_ASeededIngredient_CarriesItsDiet()
    {
        var catalogue = await _factory.CreateClientFor(Cook).GetFromJsonAsync(RecipePaths.Ingredients, RSipeJsonContext.Default.IngredientNameArray, Token);

        Assert.Equal(RSipe.Lib.Ingredients.DietLevel.Vegan, catalogue!.Single(i => i.NameEn == "onion").Diet);
    }

    [Fact]
    public async Task Get_ReturnsTheVariationsToAnotherMemberOfAPublishedRecipe()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay(0, Vegan()));
        Assert.Equal(HttpStatusCode.OK, (await PublishAsync(cook, recipe.Id)).StatusCode);

        var seen = await GetAsync(_factory.CreateClientFor(OtherCook), recipe.Id);

        Assert.Equal(["Vegan"], seen.Variations.Select(variation => variation.Name));
    }

    [Fact]
    public async Task Get_VariationsOfADraft_StayPrivate()
    {
        var recipe = await CreateAsync(_factory.CreateClientFor(Cook), Satay(0, Vegan()));

        var response = await _factory.CreateClientFor(OtherCook).GetAsync(new Uri(RecipePaths.Recipe(recipe.Id), UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Save_ReplacesTheVariationsAsAWhole()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay(0, Vegan()));
        var changed = Vegan() with { Name = "Plant based", Changes = [new(VariationChangeKind.LeaveOut, 1, null)] };

        var response = await PutAsync(cook, recipe.Id, Satay(recipe.Version, changed));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await GetAsync(cook, recipe.Id);
        var variation = Assert.Single(saved.Variations);
        Assert.Equal("Plant based", variation.Name);
        Assert.Equal(new RecipeVariationChange(VariationChangeKind.LeaveOut, 1, null), Assert.Single(variation.Changes));
        Assert.Equal(2, variation.Steps.Count);
        await _factory.WithDatabaseAsync(async database =>
        {
            // The first variation, its changes and its steps are gone, not kept next to the new one.
            Assert.Equal(1, await database.Set<RSipe.DAL.Entities.Variation>().CountAsync(Token));
            Assert.Equal(1, await database.Set<RSipe.DAL.Entities.VariationChange>().CountAsync(Token));
            Assert.Equal(2, await database.Set<RSipe.DAL.Entities.VariationStep>().CountAsync(Token));
            return 0;
        });
    }

    [Fact]
    public async Task Save_NoVariationsFieldForARecipeWithVariations_IsRefusedAndKeepsThem()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay(0, Vegan()));

        var errors = await ErrorsAsync(await PutAsync(cook, recipe.Id, Satay(recipe.Version) with { Variations = null }));

        Assert.Equal(["Required"], errors["variations"]);
        var kept = await GetAsync(cook, recipe.Id);
        Assert.Equal(recipe.Version, kept.Version);
        Assert.Single(kept.Variations);
    }

    [Fact]
    public async Task Save_WithAnEmptyList_RemovesTheVariations()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay(0, Vegan()));

        Assert.Equal(HttpStatusCode.OK, (await PutAsync(cook, recipe.Id, Satay(recipe.Version, []))).StatusCode);

        Assert.Empty((await GetAsync(cook, recipe.Id)).Variations);
    }

    [Fact]
    public async Task Save_NoVariationsFieldForARecipeWithNone_Saves()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay());

        var response = await PutAsync(cook, recipe.Id, Satay(recipe.Version) with { Variations = null });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Save_BodyWithoutTheVariationsProperty_RefusesItAsRequired()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay(0, Vegan()));
        var body = JsonSerializer.Serialize(Satay(recipe.Version), RSipeJsonContext.Default.RecipeSave);
        var withoutField = JsonSerializer.SerializeToNode(JsonDocument.Parse(body).RootElement)!.AsObject();
        withoutField.Remove("variations");

        var response = await cook.PutAsync(RecipePaths.Recipe(recipe.Id), JsonContent.Create(withoutField), Token);

        Assert.Equal(["Required"], (await ErrorsAsync(response))["variations"]);
    }

    [Fact]
    public async Task Save_OtherMemberOnAPublishedRecipe_LeavesTheVariationsAlone()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay(0, Vegan()));
        await PublishAsync(cook, recipe.Id);

        var response = await PutAsync(_factory.CreateClientFor(OtherCook), recipe.Id, Satay(recipe.Version + 1, Vegan() with { Name = "Mine" }));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Vegan", Assert.Single((await GetAsync(cook, recipe.Id)).Variations).Name);
    }

    [Fact]
    public async Task Save_StaleVersion_Returns409AndKeepsTheVariations()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay(0, Vegan()));

        var response = await PutAsync(cook, recipe.Id, Satay(recipe.Version - 1, []));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Single((await GetAsync(cook, recipe.Id)).Variations);
    }

    [Fact]
    public async Task Create_BreaksVariationRules_Returns400WithFieldsAndRules()
    {
        var variations = new[]
        {
            new RecipeVariationSave("Vegan", [new(VariationChangeKind.LeaveOut, 9, null)], [new("x", null, false, 5, null)]),
            new RecipeVariationSave("vegan", [], []),
        };

        var errors = await ErrorsAsync(await _factory.CreateClientFor(Cook).PostAsync(
            RecipePaths.Recipes, JsonContent.Create(Satay(0, variations), RSipeJsonContext.Default.RecipeSave), Token));

        Assert.Equal(["OutOfRange"], errors["variations[0].changes[0].fromLine"]);
        Assert.Equal(["OutOfRange"], errors["variations[0].steps[0].replacesStep"]);
        Assert.Equal(["NotUnique"], errors["variations[1].name"]);
    }

    [Fact]
    public async Task Create_UnknownIngredientIdInAChange_Returns400WithTheChangeField()
    {
        var variation = new RecipeVariationSave("Vegan", [new(VariationChangeKind.Add, null, new RecipeIngredientSave(1m, Unit.Piece, 999_999, null, null, null, null, false))], []);

        var errors = await ErrorsAsync(await _factory.CreateClientFor(Cook).PostAsync(
            RecipePaths.Recipes, JsonContent.Create(Satay(0, variation), RSipeJsonContext.Default.RecipeSave), Token));

        Assert.Equal(["UnknownValue"], errors["variations[0].changes[0].to.ingredient"]);
    }

    [Fact]
    public async Task Publish_VariationWithAnIngredientNoStepNames_Returns400NamingTheVariation()
    {
        var cook = _factory.CreateClientFor(Cook);
        // The lime has no step that names it.
        var draft = await CreateAsync(cook, Satay(0, Vegan("Serve it warm.")));

        var errors = await ErrorsAsync(await PublishAsync(cook, draft.Id));

        Assert.Equal(["NeedsIngredientsInSteps"], errors["variations[0].steps.ingredients"]);
        Assert.DoesNotContain("steps.ingredients", errors.Keys);
        Assert.True((await GetAsync(cook, draft.Id)).IsDraft);
    }

    [Fact]
    public async Task Publish_VariationStepNamesTheAddedIngredient_Publishes()
    {
        var cook = _factory.CreateClientFor(Cook);
        var draft = await CreateAsync(cook, Satay(0, Vegan()));

        Assert.Equal(HttpStatusCode.OK, (await PublishAsync(cook, draft.Id)).StatusCode);
        Assert.False((await GetAsync(cook, draft.Id)).IsDraft);
    }

    [Fact]
    public async Task Publish_ReplacementNamedByTheOriginalInABaseStep_IsCovered()
    {
        var cook = _factory.CreateClientFor(Cook);
        // Step 1 is not replaced: it names the chicken thigh, the original of the tofu.
        var variation = new RecipeVariationSave("Vegan", [new(VariationChangeKind.Replace, 0, Typed("tofu", 400m, Unit.Gram))], []);
        var draft = await CreateAsync(cook, Satay(0, variation));

        Assert.Equal(HttpStatusCode.OK, (await PublishAsync(cook, draft.Id)).StatusCode);
    }

    [Fact]
    public async Task Publish_ReplacedStepThatDropsAMention_NamesTheVariation()
    {
        var cook = _factory.CreateClientFor(Cook);
        // The variation's own text for step 2 leaves the onion out.
        var variation = new RecipeVariationSave("Plain", [], [new("Cook the rice with the salt.", null, false, 1, null)]);
        var draft = await CreateAsync(cook, Satay(0, variation));

        var errors = await ErrorsAsync(await PublishAsync(cook, draft.Id));

        Assert.Equal(["NeedsIngredientsInSteps"], errors["variations[0].steps.ingredients"]);
    }

    [Fact]
    public async Task Publish_VariationWithNothingInIt_Returns400()
    {
        var cook = _factory.CreateClientFor(Cook);
        var draft = await CreateAsync(cook, Satay(0, new RecipeVariationSave("Empty", [], [])));

        var errors = await ErrorsAsync(await PublishAsync(cook, draft.Id));

        Assert.Equal(["NeedsChange"], errors["variations[0]"]);
    }

    [Fact]
    public async Task Save_OfADraftWithAVariationThatMissesAnIngredient_Saves()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay());

        var response = await PutAsync(cook, recipe.Id, Satay(recipe.Version, Vegan("Serve it warm.")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Save_PublishedRecipeWithAVariationThatMissesAnIngredient_Returns400AndKeepsTheRecipe()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay(0, Vegan()));
        await PublishAsync(cook, recipe.Id);
        var published = await GetAsync(cook, recipe.Id);

        var errors = await ErrorsAsync(await PutAsync(cook, recipe.Id, Satay(published.Version, Vegan("Serve it warm."))));

        Assert.Equal(["NeedsIngredientsInSteps"], errors["variations[0].steps.ingredients"]);
        Assert.Equal(published.Version, (await GetAsync(cook, recipe.Id)).Version);
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(cook, recipe.Id, Satay(published.Version, Vegan()))).StatusCode);
    }

    [Fact]
    public async Task Ingredients_NewOneInAVariation_IsHiddenFromOthersUntilAPublishedRecipeUsesIt()
    {
        var cook = _factory.CreateClientFor(Cook);
        var other = _factory.CreateClientFor(OtherCook);
        var variation = new RecipeVariationSave(
            "Black",
            [new(VariationChangeKind.Add, null, Typed("zwarte knoflook", 1m, Unit.Piece))],
            [new("Add the zwarte knoflook.", null, false, null, 1)]);
        var draft = await CreateAsync(cook, Satay(0, variation));
        async Task<IngredientName[]> Catalogue(HttpClient client) =>
            (await client.GetFromJsonAsync(RecipePaths.Ingredients, RSipeJsonContext.Default.IngredientNameArray, Token))!;

        Assert.Contains(await Catalogue(cook), ingredient => ingredient.NameEn == "zwarte knoflook");
        Assert.DoesNotContain(await Catalogue(other), ingredient => ingredient.NameEn == "zwarte knoflook");

        Assert.Equal(HttpStatusCode.OK, (await PublishAsync(cook, draft.Id)).StatusCode);

        Assert.Contains(await Catalogue(other), ingredient => ingredient.NameEn == "zwarte knoflook");
    }

    [Fact]
    public async Task Delete_RemovesTheVariationsWithTheRecipe()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay(0, Vegan()));

        Assert.Equal(HttpStatusCode.NoContent, (await cook.DeleteAsync(new Uri(RecipePaths.Recipe(recipe.Id), UriKind.Relative), Token)).StatusCode);

        await _factory.WithDatabaseAsync(async database =>
        {
            Assert.Equal(0, await database.Set<RSipe.DAL.Entities.Variation>().CountAsync(Token));
            Assert.Equal(0, await database.Set<RSipe.DAL.Entities.VariationChange>().CountAsync(Token));
            Assert.Equal(0, await database.Set<RSipe.DAL.Entities.VariationStep>().CountAsync(Token));
            return 0;
        });
    }

    [Fact]
    public async Task Save_BaseLinesAndStepsThatAreSentAgain_KeepTheChangesAtTheirPositions()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay(0, Vegan()));

        // The editor sends the whole recipe, and lines and steps are re-created: the positions in the variation are what count.
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(cook, recipe.Id, Satay(recipe.Version, Vegan()))).StatusCode);

        var saved = await GetAsync(cook, recipe.Id);
        Assert.Equal([0, 3, null], saved.Variations[0].Changes.Select(change => change.FromLine));
    }

    [Fact]
    public void SaveEndpoints_AllowTheLargestRecipeTheRulesAllow()
    {
        // The test server does not enforce Kestrel's limit, so this checks the limit the save endpoints declare.
        // Base steps and the steps of every variation, at the most characters, and a character is at most 6 bytes of JSON (\uXXXX).
        const long Largest = (RecipeRules.StepsMax + (RecipeRules.VariationsMax * RecipeRules.StepsMax)) * RecipeRules.StepTextMax * 6;
        _ = _factory.CreateClientFor(Cook);

        var saves = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IHttpMethodMetadata>() is { HttpMethods: var methods }
                && (methods.Contains("POST") || methods.Contains("PUT"))
                && endpoint.RoutePattern.RawText!.TrimEnd('/') is RecipePaths.Recipes or $"{RecipePaths.Recipes}/{{id:int}}")
            .ToList();

        Assert.Equal(2, saves.Count);
        Assert.All(saves, endpoint => Assert.True(endpoint.Metadata.GetMetadata<IRequestSizeLimitMetadata>()!.MaxRequestBodySize >= Largest));
    }
}
