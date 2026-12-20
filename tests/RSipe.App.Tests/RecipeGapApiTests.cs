using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.RecipeApiKit;

namespace RSipe.App.Tests;

/// <summary>The gap rule over the API: a gap blocks publishing and a new ingredient name, and a draft may keep it.</summary>
public sealed class RecipeGapApiTests : IAsyncLifetime
{
    private const string Cook = "Test cook";

    private readonly AppFactory _factory = new();

    public async ValueTask InitializeAsync() => await _factory.MigrateDatabaseAsync(Token);

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    private static RecipeSave SatayWithAGapInAStep() => Satay() with
    {
        Steps =
        [
            new RecipeStep("Mix the chicken thigh with the ketjap manis ...", 15, true),
            new RecipeStep("Cook the rice with the onion and the salt.", 12, false),
        ],
    };

    [Fact]
    public async Task Publish_DraftWithAGapInAStep_Returns400AndStaysADraft()
    {
        var cook = _factory.CreateClientFor(Cook);
        var draft = await CreateAsync(cook, SatayWithAGapInAStep());

        var errors = await ErrorsAsync(await PublishAsync(cook, draft.Id));

        Assert.Equal(["HasGap"], errors["steps[0].text"]);
        Assert.True((await cook.GetFromJsonAsync(RecipePaths.Recipe(draft.Id), RSipeJsonContext.Default.RecipeDetails, Token))!.IsDraft);
    }

    [Fact]
    public async Task Save_PublishedRecipeWithAGap_Returns400()
    {
        var cook = _factory.CreateClientFor(Cook);
        var draft = await CreateAsync(cook, Satay());
        var published = (await (await PublishAsync(cook, draft.Id)).Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;

        var errors = await ErrorsAsync(await PutAsync(cook, draft.Id, Satay(published.Version) with { Name = "Chicken satay ..." }));

        Assert.Equal(["HasGap"], errors["name"]);
    }

    [Fact]
    public async Task Create_DraftWithAGapInAStep_Saves()
    {
        var cook = _factory.CreateClientFor(Cook);

        var draft = await CreateAsync(cook, SatayWithAGapInAStep());

        Assert.True(draft.IsDraft);
    }

    [Fact]
    public async Task Create_NewIngredientNameWithAGap_Returns400AndCreatesNoIngredient()
    {
        var cook = _factory.CreateClientFor(Cook);
        var before = await IngredientsAsync(cook);
        var save = Satay() with
        {
            Ingredients = [new RecipeIngredientSave(200m, Unit.Gram, null, "...", "en", null, null, false), .. Satay().Ingredients.Skip(1)],
        };

        var errors = await ErrorsAsync(await cook.PostAsync(
            RecipePaths.Recipes, JsonContent.Create(save, RSipeJsonContext.Default.RecipeSave), Token));

        Assert.Contains("HasGap", errors["ingredients[0].ingredient"]);
        var after = await IngredientsAsync(cook);
        Assert.Equal(before.Length, after.Length);
        Assert.DoesNotContain(after, ingredient => ingredient.NameEn is "..." or "…" || ingredient.NameNl is "..." or "…");
    }
}
