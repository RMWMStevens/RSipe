using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.RecipeApiKit;

namespace RSipe.App.Tests;

/// <summary>Publishing a draft: the publish rules, and the check that every ingredient is named in a step.</summary>
public sealed class RecipePublishApiTests : IAsyncLifetime
{
    private const string Cook = "Test cook";

    private readonly AppFactory _factory = new();

    public async ValueTask InitializeAsync() => await _factory.MigrateDatabaseAsync(Token);

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Publish_IncompleteDraft_Returns400WithEachReason()
    {
        var cook = _factory.CreateClientFor(Cook);
        var draft = await CreateAsync(cook, Draft("Lentil soup"));

        var errors = await ErrorsAsync(await PublishAsync(cook, draft.Id));

        Assert.Equal(["NeedsType"], errors["types"]);
        Assert.Equal(["NeedsIngredient"], errors["ingredients"]);
        Assert.Equal(["NeedsStep"], errors["steps"]);
    }

    [Fact]
    public async Task Publish_CompleteDraft_PublishesOnce()
    {
        var cook = _factory.CreateClientFor(Cook);
        var draft = await CreateAsync(cook, Satay());

        var first = await PublishAsync(cook, draft.Id);
        var second = await PublishAsync(cook, draft.Id);

        var published = (await first.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
        Assert.False(published.IsDraft);
        Assert.Equal(2, published.Version);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(2, (await second.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!.Version);
    }

    [Fact]
    public async Task Publish_IngredientNamedInNoStep_Returns400AndStaysADraft()
    {
        var cook = _factory.CreateClientFor(Cook);
        var draft = await CreateAsync(cook, Satay() with { Steps = [new RecipeStep("Mix the chicken thigh with the ketjap manis.", null, false)] });

        var errors = await ErrorsAsync(await PublishAsync(cook, draft.Id));

        Assert.Equal(["NeedsIngredientsInSteps"], errors["steps.ingredients"]);
        Assert.True((await cook.GetFromJsonAsync(RecipePaths.Recipe(draft.Id), RSipeJsonContext.Default.RecipeDetails, Token))!.IsDraft);
    }

    [Theory]
    [InlineData("Bak de kippendijen, de ketjap manis, de uien en het zout.")]
    [InlineData("Fry the CHICKEN THIGHS, the Kecap Manis, the onion and the salt.")]
    [InlineData("Fry the chicken thigh, the ketjap manis, the ui and the zout.")]
    public async Task Publish_EveryIngredientNamedInAStep_Publishes(string step)
    {
        var cook = _factory.CreateClientFor(Cook);
        var draft = await CreateAsync(cook, Satay() with { Steps = [new RecipeStep(step, null, false)] });

        Assert.Equal(HttpStatusCode.OK, (await PublishAsync(cook, draft.Id)).StatusCode);
    }

    [Fact]
    public async Task Publish_PluralOfACatalogueIngredient_CountsAsNamed()
    {
        var cook = _factory.CreateClientFor(Cook);
        var soup = await CreateAsync(cook, Draft("Soup") with
        {
            Types = RecipeTypes.Dinner,
            Ingredients = [new RecipeIngredientSave(null, Unit.Piece, null, "onion", "en", null, null, false)],
            Steps = [new RecipeStep("Chop the onions.", null, false)],
        });

        Assert.Equal(HttpStatusCode.OK, (await PublishAsync(cook, soup.Id)).StatusCode);
    }

    [Fact]
    public async Task Publish_ShortWordOfACatalogueIngredient_CountsAsNamed()
    {
        var cook = _factory.CreateClientFor(Cook);
        var toast = await CreateAsync(cook, Draft("Toast") with
        {
            Types = RecipeTypes.Breakfast,
            Ingredients = [new RecipeIngredientSave(20m, Unit.Gram, null, "roomboter", "nl", null, null, false)],
            Steps = [new RecipeStep("Smelt de boter in de pan.", null, false)],
        });

        Assert.Equal(HttpStatusCode.OK, (await PublishAsync(cook, toast.Id)).StatusCode);
    }
}
