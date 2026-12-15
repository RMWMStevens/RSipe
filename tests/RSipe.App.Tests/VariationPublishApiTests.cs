using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.VariationApiKit;

namespace RSipe.App.Tests;

/// <summary>Publishing and saving a published recipe with variations: every ingredient a variation shows is named in a step it shows.</summary>
public sealed class VariationPublishApiTests : IAsyncLifetime
{
    private const string Cook = "Test cook";

    private readonly AppFactory _factory = new();

    public async ValueTask InitializeAsync() => await _factory.MigrateDatabaseAsync(Token);

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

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
}
