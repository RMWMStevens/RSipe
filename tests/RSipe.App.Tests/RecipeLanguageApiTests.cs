using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>
/// The recipe's language through the API: it is stored, it names the slot of a new ingredient's name, a save moves a
/// name that sits in the other slot, and a variation of another member has a language of its own.
/// </summary>
public sealed class RecipeLanguageApiTests : IAsyncLifetime
{
    private const string Cook = "Test cook";
    private const string OtherCook = "Other cook";

    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _factory.MigrateDatabaseAsync(Token);

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    // A recipe with one new ingredient, named "pompoenpitten" (pumpkin seeds) unless another name is given. The line's own
    // language is the app language the member typed it in: "en" here, as in the English app.
    private static RecipeSave Recipe(string? language, string name = "pompoenpitten", string lineLanguage = "en", string title = "Soup") => new(
        title, null, RecipeTypes.Dinner, 2, YieldUnit.People, null, StepLayout.OneList, SourceKind.Own, null, null, null, 0,
        [new RecipeIngredientSave(30m, Unit.Gram, null, name, lineLanguage, null, null, false)],
        [new RecipeStep($"Roast the {name}.", null, false)],
        [],
        language);

    private static async Task<RecipeDetails> CreateAsync(HttpClient client, RecipeSave save)
    {
        var response = await client.PostAsync(RecipePaths.Recipes, JsonContent.Create(save, RSipeJsonContext.Default.RecipeSave), Token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
    }

    private static async Task<RecipeDetails> PublishAsync(HttpClient client, RecipeDetails recipe)
    {
        var response = await client.PostAsync(RecipePaths.Publish(recipe.Id), content: null, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
    }

    private static Task<HttpResponseMessage> PutAsync(HttpClient client, RecipeDetails recipe, RecipeSave save) =>
        client.PutAsync(RecipePaths.Recipe(recipe.Id), JsonContent.Create(save with { Version = recipe.Version }, RSipeJsonContext.Default.RecipeSave), Token);

    private static async Task<RecipeDetails> GetAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipe(id), RSipeJsonContext.Default.RecipeDetails, Token))!;

    // The stored names of the ingredient: (Dutch, English).
    private Task<(string? Dutch, string? English)> NamesAsync(int ingredientId) =>
        _factory.WithDatabaseAsync(async database =>
        {
            var ingredient = await database.Ingredients.AsNoTracking().SingleAsync(i => i.Id == ingredientId, Token);
            return (ingredient.NameNl, ingredient.NameEn);
        });

    [Fact]
    public async Task Create_WithALanguage_StoresItAndGivesItBack()
    {
        var client = _factory.CreateClientFor(Cook);

        var created = await CreateAsync(client, Recipe("nl"));

        Assert.Equal("nl", created.Language);
        Assert.Equal("nl", (await GetAsync(client, created.Id)).Language);
    }

    [Fact]
    public async Task Create_ANewIngredient_IsSavedInTheRecipesLanguageNotTheLinesLanguage()
    {
        var client = _factory.CreateClientFor(Cook);

        var dutch = await CreateAsync(client, Recipe("nl", "pompoenpitten", lineLanguage: "en"));
        var english = await CreateAsync(client, Recipe("en", "pumpkin seeds", lineLanguage: "nl", title: "Seeds"));

        Assert.Equal(("pompoenpitten", null), await NamesAsync(dutch.Ingredients[0].Ingredient.Id));
        Assert.Equal((null, "pumpkin seeds"), await NamesAsync(english.Ingredients[0].Ingredient.Id));
    }

    [Fact]
    public async Task Create_WithoutALanguage_KeepsNoneAndUsesTheLinesLanguage()
    {
        var client = _factory.CreateClientFor(Cook);

        var created = await CreateAsync(client, Recipe(null, "pompoenpitten", lineLanguage: "nl"));

        Assert.Null(created.Language);
        Assert.Equal(("pompoenpitten", null), await NamesAsync(created.Ingredients[0].Ingredient.Id));
    }

    [Fact]
    public async Task Save_WithoutALanguage_KeepsTheStoredOne()
    {
        var client = _factory.CreateClientFor(Cook);
        var created = await CreateAsync(client, Recipe("nl"));

        var response = await PutAsync(client, created, Recipe(null, title: "Renamed"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
        Assert.Equal(("Renamed", "nl"), (saved.Name, saved.Language));
    }

    [Fact]
    public async Task Save_ANewLanguage_ReplacesTheStoredOne()
    {
        var client = _factory.CreateClientFor(Cook);
        var created = await CreateAsync(client, Recipe("nl"));

        var response = await PutAsync(client, created, Recipe("en"));

        var saved = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
        Assert.Equal("en", saved.Language);
    }

    [Fact]
    public async Task Save_AnUnknownLanguage_IsRefused()
    {
        var client = _factory.CreateClientFor(Cook);
        var created = await CreateAsync(client, Recipe("nl"));

        var response = await PutAsync(client, created, Recipe("de"));
        var created2 = await client.PostAsync(RecipePaths.Recipes, JsonContent.Create(Recipe("fr"), RSipeJsonContext.Default.RecipeSave), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, created2.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.True(body.GetProperty("errors").TryGetProperty("language", out _));
    }

    [Fact]
    public async Task Save_ADutchNameInTheEnglishSlot_MovesToTheDutchSlot()
    {
        // The recipe was saved before the language existed, in the English app: "pompoenpitten" sits in the English slot.
        var client = _factory.CreateClientFor(Cook);
        var created = await CreateAsync(client, Recipe(null));
        var id = created.Ingredients[0].Ingredient.Id;
        Assert.Equal((null, "pompoenpitten"), await NamesAsync(id));

        var response = await PutAsync(client, created, Recipe("nl") with
        {
            Ingredients = [new RecipeIngredientSave(30m, Unit.Gram, id, null, null, null, null, false)],
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(("pompoenpitten", null), await NamesAsync(id));
        var saved = await GetAsync(client, created.Id);
        Assert.Equal(("pompoenpitten", null), (saved.Ingredients[0].Ingredient.NameNl, saved.Ingredients[0].Ingredient.NameEn));
    }

    [Fact]
    public async Task Save_TheNameIsTypedAgain_FindsTheIngredientAndMovesIt()
    {
        var client = _factory.CreateClientFor(Cook);
        var created = await CreateAsync(client, Recipe(null));
        var id = created.Ingredients[0].Ingredient.Id;

        await PutAsync(client, created, Recipe("nl", "Pompoenpitten"));

        Assert.Equal(("pompoenpitten", null), await NamesAsync(id));
    }

    [Fact]
    public async Task Save_AnotherRecipeUsesTheName_LeavesItInItsSlot()
    {
        var client = _factory.CreateClientFor(Cook);
        var first = await CreateAsync(client, Recipe(null));
        var id = first.Ingredients[0].Ingredient.Id;
        // An English recipe uses the same ingredient: the English slot may be right there.
        var second = await CreateAsync(client, Recipe("en", title: "Seeds"));
        Assert.Equal(id, second.Ingredients[0].Ingredient.Id);

        await PutAsync(client, first, Recipe("nl"));

        Assert.Equal((null, "pompoenpitten"), await NamesAsync(id));
    }

    [Fact]
    public async Task Save_ASeedIngredient_IsNeverMoved()
    {
        var client = _factory.CreateClientFor(Cook);
        var created = await CreateAsync(client, Recipe("nl", "ui", lineLanguage: "nl"));
        var ingredient = created.Ingredients[0].Ingredient;

        await PutAsync(client, created, Recipe("en", "ui", lineLanguage: "nl"));

        Assert.Equal(("ui", "onion"), await NamesAsync(ingredient.Id));
    }

    [Fact]
    public async Task Save_ANameOnlyAVariationUses_MovesToTheNewLanguage()
    {
        var client = _factory.CreateClientFor(Cook);
        var withVariation = Recipe("en") with
        {
            Variations =
            [
                new RecipeVariationSave(
                    "Coconut",
                    [new RecipeVariationChangeSave(VariationChangeKind.Add, null, new RecipeIngredientSave(200m, Unit.Gram, null, "pandanblad", "en", null, null, false))],
                    [new RecipeVariationStep("Add the pandanblad.", null, false, null, -1)]),
            ],
        };
        var created = await CreateAsync(client, withVariation);
        var id = created.Variations[0].Changes[0].To!.Ingredient.Id;
        Assert.Equal((null, "pandanblad"), await NamesAsync(id));

        await PutAsync(client, created, withVariation with { Language = "nl" });

        Assert.Equal(("pandanblad", null), await NamesAsync(id));
    }

    [Fact]
    public async Task Save_WithoutALanguage_ANewIngredientTakesTheStoredLanguageNotTheLines()
    {
        var client = _factory.CreateClientFor(Cook);
        var created = await CreateAsync(client, Recipe("nl"));

        await PutAsync(client, created, Recipe(null, "pandanblad", lineLanguage: "en"));

        var saved = await GetAsync(client, created.Id);
        Assert.Equal("nl", saved.Language);
        Assert.Equal(("pandanblad", null), await NamesAsync(saved.Ingredients[0].Ingredient.Id));
    }

    [Fact]
    public async Task Add_AVariation_TakesTheRecipesLanguageForItsNewIngredients()
    {
        var author = _factory.CreateClientFor(Cook);
        var recipe = await PublishAsync(author, await CreateAsync(author, Recipe("nl")));

        var added = await AddAsync(_factory.CreateClientFor(OtherCook), recipe, "Extra", "pandanblad");

        Assert.Equal("nl", added.Language);
        Assert.Equal(("pandanblad", null), await NamesAsync(added.Variation.Changes[0].To!.Ingredient.Id));
    }

    [Fact]
    public async Task Add_AVariationInItsOwnLanguage_SavesTheNameInThatSlot()
    {
        var author = _factory.CreateClientFor(Cook);
        var recipe = await PublishAsync(author, await CreateAsync(author, Recipe("nl")));

        var added = await AddAsync(_factory.CreateClientFor(OtherCook), recipe, "Extra", "dragon fruit", language: "en");

        Assert.Equal("en", added.Language);
        Assert.Equal((null, "dragon fruit"), await NamesAsync(added.Variation.Changes[0].To!.Ingredient.Id));
    }

    [Fact]
    public async Task Save_AVariationWithoutALanguage_KeepsItsOwn()
    {
        var author = _factory.CreateClientFor(Cook);
        var recipe = await PublishAsync(author, await CreateAsync(author, Recipe("nl")));
        var other = _factory.CreateClientFor(OtherCook);
        var added = await AddAsync(other, recipe, "Extra", "dragon fruit", language: "en");

        var save = new ContributedVariationSave(
            recipe.Version,
            "Extra",
            [new(VariationChangeKind.Add, null, new RecipeIngredientSave(1m, Unit.Piece, null, "dragon fruit", "nl", null, null, false))],
            [new("Add the dragon fruit.", null, false, null, 0)],
            VariationCode.Other);
        var response = await other.PutAsync(RecipePaths.Variation(recipe.Id, added.Id), JsonContent.Create(save, RSipeJsonContext.Default.ContributedVariationSave), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ContributedVariation, Token))!;
        Assert.Equal("en", saved.Language);
    }

    [Fact]
    public async Task Add_AVariationWithAnUnknownLanguage_IsRefused()
    {
        var author = _factory.CreateClientFor(Cook);
        var recipe = await PublishAsync(author, await CreateAsync(author, Recipe("nl")));
        var save = new ContributedVariationSave(
            recipe.Version, "Extra", [new(VariationChangeKind.Add, null, new RecipeIngredientSave(1m, Unit.Piece, null, "kurkuma", "nl", null, null, false))], [], VariationCode.Other, "de");

        var response = await _factory.CreateClientFor(OtherCook).PostAsync(
            RecipePaths.Variations(recipe.Id), JsonContent.Create(save, RSipeJsonContext.Default.ContributedVariationSave), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<ContributedVariation> AddAsync(HttpClient client, RecipeDetails recipe, string name, string ingredient, string? language = null)
    {
        var save = new ContributedVariationSave(
            recipe.Version,
            name,
            [new(VariationChangeKind.Add, null, new RecipeIngredientSave(1m, Unit.Piece, null, ingredient, "en", null, null, false))],
            [new($"Add the {ingredient}.", null, false, null, 0)],
            VariationCode.Other,
            language);
        var response = await client.PostAsync(RecipePaths.Variations(recipe.Id), JsonContent.Create(save, RSipeJsonContext.Default.ContributedVariationSave), Token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ContributedVariation, Token))!;
    }
}
