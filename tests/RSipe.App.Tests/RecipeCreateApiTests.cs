using System.Net.Http.Headers;
using System.Text;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.RecipeApiKit;

namespace RSipe.App.Tests;

/// <summary>Creating a recipe: what comes back, the catalogue ingredient a new name finds, and the rules a bad body breaks.</summary>
public sealed class RecipeCreateApiTests : IAsyncLifetime
{
    private const string Cook = "Test cook";
    private const string OtherCook = "Other cook";

    private readonly AppFactory _factory = new();

    public async ValueTask InitializeAsync() => await _factory.MigrateDatabaseAsync(Token);

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Create_ReturnsDraftWithEveryField()
    {
        var created = await CreateAsync(_factory.CreateClientFor(Cook), Satay());

        Assert.True(created.IsDraft);
        Assert.True(created.IsMine);
        Assert.Equal(Cook, created.AuthorName);
        Assert.Equal(1, created.Version);
        Assert.Equal("Chicken satay with rice", created.Name);
        Assert.Equal(RecipeTypes.Dinner, created.Types);
        Assert.Equal((4, YieldUnit.People, 40), (created.YieldAmount, created.YieldUnit, created.ReadyInMinutes));
        Assert.Equal((SourceKind.Website, "Satay Corner", "https://example.com/satay"), (created.SourceKind, created.SourceName, created.SourceLink));
        Assert.Equal("chicken thigh", created.Ingredients[0].Ingredient.NameEn, ignoreCase: true);
        Assert.Equal("ketjap manis", created.Ingredients[1].Ingredient.NameNl, ignoreCase: true);
        Assert.Equal("onion", created.Ingredients[2].Ingredient.NameEn, ignoreCase: true);
        Assert.Equal("salt", created.Ingredients[3].Ingredient.NameEn, ignoreCase: true);
        Assert.Equal([null, null, "For the sauce", "For the sauce"], created.Ingredients.Select(line => line.Section));
        Assert.Null(created.Ingredients[3].Amount);
        Assert.Equal(["Mix the chicken thigh with the ketjap manis.", "Cook the rice with the onion and the salt."], created.Steps.Select(step => step.Text));
        Assert.True(created.Steps[0].IsPrep);
    }

    [Fact]
    public async Task Create_NewIngredientName_ReusesCatalogueEntryWithSameNormalizedName()
    {
        var client = _factory.CreateClientFor(Cook);
        var first = await CreateAsync(client, Draft("First") with
        {
            Ingredients = [new RecipeIngredientSave(1m, Unit.Piece, null, "Zwarte knoflook", "nl", null, null, false)],
        });
        var second = await CreateAsync(client, Draft("Second") with
        {
            Ingredients = [new RecipeIngredientSave(1m, Unit.Piece, null, "  zwarte   KNOFLOOK ", "en", null, null, false)],
        });

        var ingredient = Assert.Single(first.Ingredients).Ingredient;
        Assert.Equal("Zwarte knoflook", ingredient.NameNl);
        Assert.Null(ingredient.NameEn);
        Assert.Equal(ingredient.Id, Assert.Single(second.Ingredients).Ingredient.Id);
    }

    [Fact]
    public async Task Create_BreaksRules_Returns400WithFieldsAndRules()
    {
        var save = Satay() with
        {
            Name = "",
            SourceLink = "javascript:alert(1)",
            YieldAmount = 0,
            Ingredients = [new RecipeIngredientSave(0m, Unit.Gram, null, "rice", "en", null, null, false)],
            Steps = [new RecipeStep("Cook.", 1441, false)],
        };

        var errors = await ErrorsAsync(await _factory.CreateClientFor(Cook).PostAsync(
            RecipePaths.Recipes, JsonContent.Create(save, RSipeJsonContext.Default.RecipeSave), Token));

        Assert.Equal(["Required"], errors["name"]);
        Assert.Equal(["LinkNotWeb"], errors["sourceLink"]);
        Assert.Equal(["OutOfRange"], errors["yieldAmount"]);
        Assert.Equal(["OutOfRange"], errors["ingredients[0].amount"]);
        Assert.Equal(["OutOfRange"], errors["steps[0].durationMinutes"]);
    }

    [Fact]
    public async Task Create_WebsiteWithoutLink_Returns400()
    {
        var errors = await ErrorsAsync(await _factory.CreateClientFor(Cook).PostAsync(
            RecipePaths.Recipes, JsonContent.Create(Satay() with { SourceLink = null }, RSipeJsonContext.Default.RecipeSave), Token));

        Assert.Equal(["Required"], errors["sourceLink"]);
    }

    [Fact]
    public async Task Create_UnknownIngredientId_Returns400()
    {
        var save = Draft("Soup") with { Ingredients = [new RecipeIngredientSave(1m, Unit.Piece, 999_999, null, null, null, null, false)] };

        var errors = await ErrorsAsync(await _factory.CreateClientFor(Cook).PostAsync(
            RecipePaths.Recipes, JsonContent.Create(save, RSipeJsonContext.Default.RecipeSave), Token));

        Assert.Equal(["UnknownValue"], errors["ingredients[0].ingredient"]);
    }

    [Fact]
    public async Task Create_HiddenIngredientId_Returns400ForOthersButNotForTheAuthor()
    {
        var cook = _factory.CreateClientFor(Cook);
        var other = _factory.CreateClientFor(OtherCook);
        var draft = await CreateAsync(cook, Draft("Soup") with
        {
            Ingredients = [new RecipeIngredientSave(1m, Unit.Piece, null, "zwarte knoflook", "nl", null, null, false)],
        });
        var hiddenId = draft.Ingredients[0].Ingredient.Id;
        var byId = Draft("Stew") with { Ingredients = [new RecipeIngredientSave(1m, Unit.Piece, hiddenId, null, null, null, null, false)] };

        var errors = await ErrorsAsync(await other.PostAsync(
            RecipePaths.Recipes, JsonContent.Create(byId, RSipeJsonContext.Default.RecipeSave), Token));
        var own = await CreateAsync(cook, byId);

        Assert.Equal(["UnknownValue"], errors["ingredients[0].ingredient"]);
        Assert.Equal(hiddenId, own.Ingredients[0].Ingredient.Id);
    }

    [Fact]
    public async Task Create_BodyNotJson_Returns400()
    {
        var content = new StringContent("{ not json", Encoding.UTF8, new MediaTypeHeaderValue("application/json"));

        var response = await _factory.CreateClientFor(Cook).PostAsync(RecipePaths.Recipes, content, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
