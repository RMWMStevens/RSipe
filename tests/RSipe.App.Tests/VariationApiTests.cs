using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.VariationApiKit;

namespace RSipe.App.Tests;

/// <summary>Variations in the recipe API: what a create and a get send, the rules a create breaks, the catalogue, and the delete.</summary>
public sealed class VariationApiTests : IAsyncLifetime
{
    private const string Cook = "Test cook";
    private const string OtherCook = "Other cook";

    private readonly AppFactory _factory = new();

    public async ValueTask InitializeAsync() => await _factory.MigrateDatabaseAsync(Token);

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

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

    private const RSipe.Lib.Ingredients.Allergens BreadAllergens =
        RSipe.Lib.Ingredients.Allergens.Gluten | RSipe.Lib.Ingredients.Allergens.Soybeans | RSipe.Lib.Ingredients.Allergens.Milk;

    // The code check of a Gluten free or Dairy free variation reads the allergens (R8 of contributed variations).
    [Fact]
    public async Task Ingredients_ASeededIngredient_CarriesItsAllergens()
    {
        var catalogue = await _factory.CreateClientFor(Cook).GetFromJsonAsync(RecipePaths.Ingredients, RSipeJsonContext.Default.IngredientNameArray, Token);

        Assert.Equal(
            (BreadAllergens, RSipe.Lib.Ingredients.Allergens.None),
            (catalogue!.Single(i => i.NameEn == "bread").Allergens, catalogue!.Single(i => i.NameEn == "onion").Allergens));
    }

    [Fact]
    public async Task Create_ASeededIngredient_CarriesItsAllergensOnTheLine()
    {
        var withBread = Satay(0) with
        {
            Ingredients = [Typed("bread", 4m, Unit.Piece)],
            Steps = [new RecipeStep("Toast the bread.", null, false)],
        };

        var created = await CreateAsync(_factory.CreateClientFor(Cook), withBread);

        Assert.Equal(BreadAllergens, created.Ingredients.Single().Ingredient.Allergens);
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
}
