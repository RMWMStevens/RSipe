using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.RecipeApiKit;

namespace RSipe.App.Tests;

/// <summary>Saving a recipe: the whole recipe is replaced, a stale version is refused, and a published recipe keeps to the publish rules.</summary>
public sealed class RecipeSaveApiTests : IAsyncLifetime
{
    private const string Cook = "Test cook";

    private readonly AppFactory _factory = new();

    public async ValueTask InitializeAsync() => await _factory.MigrateDatabaseAsync(Token);

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Save_ReplacesTheWholeRecipeAndRaisesVersion()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay());

        var response = await PutAsync(cook, recipe.Id, Satay(version: 1) with
        {
            Name = "Satay for a crowd",
            SourceKind = SourceKind.Product,
            SourceBrand = "Conimex",
            SourceName = null,
            SourceLink = null,
            Ingredients = [new RecipeIngredientSave(2m, Unit.Piece, recipe.Ingredients[2].Ingredient.Id, null, null, null, null, true)],
            Steps = [new RecipeStep("Fry everything.", null, false)],
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
        Assert.Equal(2, saved.Version);
        Assert.Equal("Satay for a crowd", saved.Name);
        Assert.Equal((SourceKind.Product, "Conimex", null, null), (saved.SourceKind, saved.SourceBrand, saved.SourceName, saved.SourceLink));
        Assert.True(Assert.Single(saved.Ingredients).DontScale);
        Assert.Equal("Fry everything.", Assert.Single(saved.Steps).Text);
        var again = await cook.GetFromJsonAsync(RecipePaths.Recipe(recipe.Id), RSipeJsonContext.Default.RecipeDetails, Token);
        // The records hold lists, which compare by reference: compare the lists apart.
        Assert.Equal(
            saved with { Ingredients = [], Steps = [], Variations = [], ContributedVariations = [] },
            again! with { Ingredients = [], Steps = [], Variations = [], ContributedVariations = [] });
        Assert.Equal(saved.Ingredients, again.Ingredients);
        Assert.Equal(saved.Steps, again.Steps);
        Assert.Empty(saved.Variations);
        Assert.Empty(again.Variations);
    }

    [Fact]
    public async Task Save_OlderVersion_Returns409AndKeepsTheRecipe()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay());
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(cook, recipe.Id, Satay(version: 1) with { Name = "From the phone" })).StatusCode);

        var stale = await PutAsync(cook, recipe.Id, Satay(version: 1) with { Name = "From the laptop" });

        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var stored = await cook.GetFromJsonAsync(RecipePaths.Recipe(recipe.Id), RSipeJsonContext.Default.RecipeDetails, Token);
        Assert.Equal("From the phone", stored!.Name);
    }

    [Fact]
    public async Task Save_PublishedRecipeWithoutSteps_Returns400()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay());
        await PublishAsync(cook, recipe.Id);

        var errors = await ErrorsAsync(await PutAsync(cook, recipe.Id, Satay(version: 2) with { Steps = [] }));

        Assert.Equal(["NeedsStep"], errors["steps"]);
    }

    [Fact]
    public async Task Save_PublishedRecipeLosesANamedIngredient_Returns400AndKeepsTheRecipe()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay());
        await PublishAsync(cook, recipe.Id);

        var errors = await ErrorsAsync(await PutAsync(cook, recipe.Id, Satay(version: 2) with { Steps = [new RecipeStep("Cook the rice with the onion.", null, false)] }));

        Assert.Equal(["NeedsIngredientsInSteps"], errors["steps.ingredients"]);
        var stored = (await cook.GetFromJsonAsync(RecipePaths.Recipe(recipe.Id), RSipeJsonContext.Default.RecipeDetails, Token))!;
        Assert.Equal(2, stored.Version);
        Assert.Equal(2, stored.Steps.Count);
    }

    [Fact]
    public async Task Save_PublishedRecipeWithAllIngredientsNamed_Saves()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay());
        await PublishAsync(cook, recipe.Id);

        var response = await PutAsync(cook, recipe.Id, Satay(version: 2) with { Steps = [new RecipeStep("Fry the chicken thigh, ketjap manis, onion and salt.", null, false)] });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Save_PublishedRecipeByIngredientId_UsesTheCatalogueNames()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay());
        await PublishAsync(cook, recipe.Id);
        var onion = recipe.Ingredients[2].Ingredient;
        var line = new RecipeIngredientSave(2m, Unit.Piece, onion.Id, null, null, null, null, false);

        // The save carries the id only: the server finds the name in the catalogue.
        var named = await PutAsync(cook, recipe.Id, Satay(version: 2) with { Ingredients = [line], Steps = [new RecipeStep($"Chop the {onion.NameEn}.", null, false)] });
        var unnamed = await PutAsync(cook, recipe.Id, Satay(version: 3) with { Ingredients = [line], Steps = [new RecipeStep("Chop something.", null, false)] });

        Assert.Equal(HttpStatusCode.OK, named.StatusCode);
        Assert.Equal(["NeedsIngredientsInSteps"], (await ErrorsAsync(unnamed))["steps.ingredients"]);
    }

    [Theory]
    [InlineData("Fry the chicken thigh, ketjap manis, onion, salt and the Dragon Fruit.", HttpStatusCode.OK)]
    [InlineData("Fry the chicken thigh, ketjap manis, onion and salt.", HttpStatusCode.BadRequest)]
    public async Task Save_PublishedRecipeWithANewIngredient_NeedsItsTypedNameInAStep(string step, HttpStatusCode expected)
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay());
        await PublishAsync(cook, recipe.Id);
        var withNew = Satay(version: 2) with
        {
            Ingredients = [.. Satay().Ingredients, new RecipeIngredientSave(1m, Unit.Piece, null, "dragon fruit", "en", null, null, false)],
            Steps = [new RecipeStep(step, null, false)],
        };

        var response = await PutAsync(cook, recipe.Id, withNew);

        Assert.Equal(expected, response.StatusCode);
        if (expected == HttpStatusCode.BadRequest)
        {
            Assert.Equal(["NeedsIngredientsInSteps"], (await ErrorsAsync(response))["steps.ingredients"]);
        }
    }

    [Fact]
    public async Task Save_DraftWithAnIngredientNamedInNoStep_Saves()
    {
        var cook = _factory.CreateClientFor(Cook);
        var draft = await CreateAsync(cook, Satay());

        var response = await PutAsync(cook, draft.Id, Satay(version: 1) with { Steps = [new RecipeStep("Cook the rice.", null, false)] });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
