using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.RecipeApiKit;

namespace RSipe.App.Tests;

/// <summary>The ingredient catalogue the API sends: the seed list, and which new ingredients others may see.</summary>
public sealed class RecipeIngredientsApiTests : IAsyncLifetime
{
    private const string Cook = "Test cook";
    private const string OtherCook = "Other cook";

    private readonly AppFactory _factory = new();

    public async ValueTask InitializeAsync() => await _factory.MigrateDatabaseAsync(Token);

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Ingredients_FreshDatabase_HasTheSeedList()
    {
        var ingredients = await _factory.CreateClientFor(Cook)
            .GetFromJsonAsync(RecipePaths.Ingredients, RSipeJsonContext.Default.IngredientNameArray, Token);

        Assert.InRange(ingredients!.Length, 500, 600);
        Assert.Contains(ingredients, i => i is { NameEn: "onion", NameNl: "ui", PluralEn: "onions", PluralNl: "uien" });
        Assert.All(ingredients, i => Assert.False(string.IsNullOrEmpty(i.NameNl) || string.IsNullOrEmpty(i.NameEn)));
    }

    [Theory]
    [InlineData("nl", null, Unit.None, "rode paprika")]
    [InlineData("nl", 1, Unit.Teaspoon, "paprikapoeder")]
    [InlineData("en", 2, Unit.None, "rode paprika")]
    [InlineData("en", null, Unit.Gram, "paprikapoeder")]
    public async Task Create_ATypedPaprika_IsTheVegetableOrTheSpiceByLanguageAndUnit(string language, int? amount, Unit unit, string expected)
    {
        var recipe = Satay() with
        {
            Ingredients = [new RecipeIngredientSave(amount, unit, null, "Paprika", language, null, null, false)],
            Steps = [new RecipeStep("Cook.", null, false)],
        };

        var created = await CreateAsync(_factory.CreateClientFor(Cook), recipe);

        Assert.Equal(expected, created.Ingredients.Single().Ingredient.NameNl);
    }

    [Theory]
    [InlineData("Wortels", "wortel")]
    [InlineData("onions", "ui")]
    public async Task Create_ATypedPlural_TakesItsIngredient(string typed, string expected)
    {
        var client = _factory.CreateClientFor(Cook);
        var before = (await IngredientsAsync(client)).Length;
        var recipe = Satay() with
        {
            Ingredients = [new RecipeIngredientSave(2m, Unit.None, null, typed, "nl", null, null, false)],
            Steps = [new RecipeStep("Cook.", null, false)],
        };

        var created = await CreateAsync(client, recipe);

        Assert.Equal(expected, created.Ingredients.Single().Ingredient.NameNl);
        Assert.Equal(before, (await IngredientsAsync(client)).Length);
    }

    [Fact]
    public async Task Create_ATypedShortWord_TakesItsIngredient()
    {
        await _factory.AddIngredientAsync("testroomboter", "test butter", verified: true);
        await _factory.WithDatabaseAsync(database => database.Ingredients.Where(row => row.NameNl == "testroomboter")
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.ShortNames, "testboter"), TestContext.Current.CancellationToken));
        var recipe = Satay() with
        {
            Ingredients = [new RecipeIngredientSave(2m, Unit.None, null, "Testboter", "nl", null, null, false)],
            Steps = [new RecipeStep("Cook.", null, false)],
        };

        var created = await CreateAsync(_factory.CreateClientFor(Cook), recipe);

        Assert.Equal("testroomboter", created.Ingredients.Single().Ingredient.NameNl);
    }

    [Fact]
    public async Task Ingredients_NewOneInADraft_IsHiddenFromOthersUntilAPublishedRecipeUsesIt()
    {
        var cook = _factory.CreateClientFor(Cook);
        var other = _factory.CreateClientFor(OtherCook);
        var garlic = Satay() with
        {
            Ingredients = [new RecipeIngredientSave(1m, Unit.Piece, null, "zwarte knoflook", "nl", null, null, false)],
            Steps = [new RecipeStep("Bak de zwarte knoflook.", null, false)],
        };
        var draft = await CreateAsync(cook, garlic);

        Assert.Single(await IngredientsAsync(cook), i => i.NameNl == "zwarte knoflook");
        Assert.DoesNotContain(await IngredientsAsync(other), i => i.NameNl == "zwarte knoflook");

        // The same name typed by someone else reuses the hidden row: only the name is shared.
        var second = await CreateAsync(other, garlic with { Ingredients = [garlic.Ingredients[0] with { NewIngredientName = "Zwarte  KNOFLOOK" }] });
        Assert.Equal(draft.Ingredients[0].Ingredient.Id, second.Ingredients[0].Ingredient.Id);
        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(other, second.Id)).StatusCode);
        Assert.DoesNotContain(await IngredientsAsync(other), i => i.NameNl == "zwarte knoflook");

        Assert.Equal(HttpStatusCode.OK, (await PublishAsync(cook, draft.Id)).StatusCode);
        Assert.Single(await IngredientsAsync(other), i => i.NameNl == "zwarte knoflook");

        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(cook, draft.Id)).StatusCode);
        Assert.DoesNotContain(await IngredientsAsync(other), i => i.NameNl == "zwarte knoflook");
        Assert.DoesNotContain(await IngredientsAsync(cook), i => i.NameNl == "zwarte knoflook");
    }

    [Fact]
    public async Task Ingredients_CatalogueCarriesTheShortWords()
    {
        var cook = _factory.CreateClientFor(Cook);

        var catalogue = (await cook.GetFromJsonAsync(RecipePaths.Ingredients, RSipeJsonContext.Default.IngredientNameArray, Token))!;

        Assert.Contains("boter", catalogue.Single(ingredient => ingredient.NameNl == "roomboter").ShortWords);
    }

    [Fact]
    public async Task Recipe_Lines_CarryTheCataloguesPackSize()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = Satay() with
        {
            Ingredients =
            [
                new RecipeIngredientSave(300m, Unit.Gram, null, "butter", "en", null, null, false),
                new RecipeIngredientSave(1m, Unit.Piece, null, "onion", "en", null, null, false),
                new RecipeIngredientSave(1m, Unit.Piece, null, "zwarte knoflook", "nl", null, null, false),
            ],
            Steps = [new RecipeStep("Melt the butter with the onion and the zwarte knoflook.", null, false)],
        };

        var draft = await CreateAsync(cook, recipe);

        // A loose onion and a member's own ingredient have no pack.
        Assert.Equal([new PackSize(250, Unit.Gram), null, null], draft.Ingredients.Select(line => line.Pack));
    }
}
