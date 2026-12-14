using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Security;
using RSipe.App.Tests.Support;
using RSipe.DAL;
using RSipe.Lib;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

public sealed class RecipeApiTests : IAsyncLifetime
{
    private const string Cook = "Test cook";
    private const string OtherCook = "Other cook";

    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _factory.MigrateDatabaseAsync(Token);

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    // The satay recipe of the mockup. All four ingredients are in the seed list, named in either language.
    private static RecipeSave Satay(int version = 0) => new(
        "Chicken satay with rice",
        "Sweet and spicy chicken with a quick peanut sauce.",
        RecipeTypes.Dinner,
        4,
        YieldUnit.People,
        40,
        StepLayout.PrepFirst,
        SourceKind.Website,
        "Satay Corner",
        null,
        "https://example.com/satay",
        version,
        [
            new RecipeIngredientSave(600m, Unit.Gram, null, "chicken thigh", "en", null, "in cubes", false),
            new RecipeIngredientSave(3m, Unit.Tablespoon, null, "Ketjap manis", "nl", null, null, false),
            new RecipeIngredientSave(1m, Unit.Piece, null, "onion", "en", "For the sauce", "finely chopped", false),
            new RecipeIngredientSave(null, Unit.None, null, "salt", "en", "For the sauce", "to taste", false),
        ],
        [
            new RecipeStep("Mix the chicken thigh with the ketjap manis.", 15, true),
            new RecipeStep("Cook the rice with the onion and the salt.", 12, false),
        ]);

    private static RecipeSave Draft(string name) => new(
        name, null, RecipeTypes.None, 2, YieldUnit.People, null, StepLayout.OneList, SourceKind.Own, null, null, null, 0, [], []);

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

    private static async Task<RecipeSummary[]> ListAsync(HttpClient client) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipes, RSipeJsonContext.Default.RecipeSummaryArray, Token))!;

    private static async Task<IngredientName[]> IngredientsAsync(HttpClient client) =>
        (await client.GetFromJsonAsync(RecipePaths.Ingredients, RSipeJsonContext.Default.IngredientNameArray, Token))!;

    private static Task<HttpResponseMessage> DeleteAsync(HttpClient client, int id) =>
        client.DeleteAsync(new Uri(RecipePaths.Recipe(id), UriKind.Relative), Token);

    private static async Task<Dictionary<string, string[]>> ErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        return body.GetProperty("errors").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.EnumerateArray().Select(v => v.GetString()!).ToArray());
    }

    [Theory]
    [InlineData("GET", "/api/v1/recipes")]
    [InlineData("GET", "/api/v1/recipes/1")]
    [InlineData("POST", "/api/v1/recipes")]
    [InlineData("PUT", "/api/v1/recipes/1")]
    [InlineData("POST", "/api/v1/recipes/1/publish")]
    [InlineData("DELETE", "/api/v1/recipes/1")]
    [InlineData("GET", "/api/v1/ingredients")]
    public async Task Call_WithoutUser_Returns401(string method, string path)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PUT")
            request.Content = JsonContent.Create(Satay(), RSipeJsonContext.Default.RecipeSave);

        var response = await _factory.CreateClient().SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Call_InProduction_HasNoDevelopmentSignIn()
    {
        await using var production = new AppFactory { EnvironmentName = "Production", Settings = AppFactory.ProductionMailSettings };
        await production.MigrateDatabaseAsync(Token);
        // Production only accepts its own host names, and 127.0.0.1 for Apache.
        var client = production.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("http://127.0.0.1"), HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", $"{DevelopmentSignIn.CookieName}=Test%20cook");

        var list = await client.GetAsync(new Uri(RecipePaths.Recipes, UriKind.Relative), Token);
        var signIn = await client.GetAsync(new Uri(DevelopmentSignIn.SignInPath, UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, signIn.StatusCode);
    }

    [Fact]
    public async Task SignIn_SetsCookieThatSignsIn()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync(new Uri($"{DevelopmentSignIn.SignInPath}?name=Mia", UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/app/", response.Headers.Location?.OriginalString);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{DevelopmentSignIn.CookieName}=Mia;", cookie, StringComparison.Ordinal);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri(RecipePaths.Recipes, UriKind.Relative), Token)).StatusCode);
    }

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
    public async Task Get_SendsTheCataloguesSupermarketSectionAndStapleFlagWithEachLine()
    {
        var client = _factory.CreateClientFor(Cook);
        var created = await CreateAsync(client, Satay());

        var recipe = (await client.GetFromJsonAsync(RecipePaths.Recipe(created.Id), RSipeJsonContext.Default.RecipeDetails, Token))!;

        // Chicken thigh, ketjap manis, onion, salt: the seed list's sections, and salt is its only staple here.
        Assert.Equal(
            [SupermarketSection.MeatFishVegetarian, SupermarketSection.PastaRiceWorld, SupermarketSection.VegetablesFruit, SupermarketSection.SoupsSaucesHerbsOil],
            recipe.Ingredients.Select(line => line.ShopSection));
        Assert.Equal([false, false, false, true], recipe.Ingredients.Select(line => line.IsStaple));
    }

    [Fact]
    public async Task Get_AnIngredientTypedInTheRecipe_HasNoSectionAndIsNoStaple()
    {
        var client = _factory.CreateClientFor(Cook);
        var created = await CreateAsync(client, Draft("New") with
        {
            Ingredients = [new RecipeIngredientSave(1m, Unit.Piece, null, "Zwarte knoflook", "nl", null, null, false)],
        });

        var line = Assert.Single(created.Ingredients);

        Assert.Null(line.ShopSection);
        Assert.False(line.IsStaple);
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
    public async Task Ingredients_FreshDatabase_HasTheSeedList()
    {
        var ingredients = await _factory.CreateClientFor(Cook)
            .GetFromJsonAsync(RecipePaths.Ingredients, RSipeJsonContext.Default.IngredientNameArray, Token);

        Assert.InRange(ingredients!.Length, 180, 230);
        Assert.Contains(ingredients, i => i is { NameEn: "onion", NameNl: "ui", PluralEn: "onions", PluralNl: "uien" });
        Assert.All(ingredients, i => Assert.False(string.IsNullOrEmpty(i.NameNl) || string.IsNullOrEmpty(i.NameEn)));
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
    public async Task List_ShowsPublishedRecipesAndOwnDraftsNewestFirst()
    {
        var cook = _factory.CreateClientFor(Cook);
        var other = _factory.CreateClientFor(OtherCook);
        var published = await CreateAsync(cook, Satay());
        Assert.Equal(HttpStatusCode.OK, (await PublishAsync(cook, published.Id)).StatusCode);
        var myDraft = await CreateAsync(cook, Draft("My draft"));
        var otherDraft = await CreateAsync(other, Draft("Other draft"));
        var otherPublished = await CreateAsync(other, Satay() with { Name = "Banana bread", Types = RecipeTypes.Baking });
        Assert.Equal(HttpStatusCode.OK, (await PublishAsync(other, otherPublished.Id)).StatusCode);

        var list = await ListAsync(cook);

        Assert.Equal([otherPublished.Id, myDraft.Id, published.Id], list.Select(r => r.Id));
        Assert.DoesNotContain(list, r => r.Id == otherDraft.Id);
        // The listed time is when the recipe was made (a draft) or published, so it is recent.
        Assert.All(list, recipe => Assert.True(recipe.ListedAt > DateTime.UtcNow.AddMinutes(-10)));
        // The version is the one the offline copies compare: 1 for a new draft, 2 after the publish.
        Assert.Equal(new RecipeSummary(myDraft.Id, "My draft", RecipeTypes.None, null, Cook, true, true, ListedAt: list[1].ListedAt, Version: 1), list[1]);
        Assert.Equal(new RecipeSummary(otherPublished.Id, "Banana bread", RecipeTypes.Baking, 40, OtherCook, false, false, ListedAt: list[0].ListedAt, Version: 2), list[0]);
    }

    [Fact]
    public async Task Get_SomeoneElsesDraft_Returns404()
    {
        var draft = await CreateAsync(_factory.CreateClientFor(Cook), Draft("Secret"));

        var response = await _factory.CreateClientFor(OtherCook).GetAsync(new Uri(RecipePaths.Recipe(draft.Id), UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Get_PublishedRecipe_OthersSeeItButNotAsTheirs()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay());
        await PublishAsync(cook, recipe.Id);

        var seen = await _factory.CreateClientFor(OtherCook)
            .GetFromJsonAsync(RecipePaths.Recipe(recipe.Id), RSipeJsonContext.Default.RecipeDetails, Token);

        Assert.False(seen!.IsMine);
        Assert.False(seen.IsDraft);
        Assert.Equal(Cook, seen.AuthorName);
    }

    [Fact]
    public async Task OtherUser_CantSavePublishOrDeletePublishedRecipe()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay());
        await PublishAsync(cook, recipe.Id);
        var other = _factory.CreateClientFor(OtherCook);

        var save = await PutAsync(other, recipe.Id, Satay(version: 2));
        var publish = await PublishAsync(other, recipe.Id);
        var delete = await other.DeleteAsync(new Uri(RecipePaths.Recipe(recipe.Id), UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.Forbidden, save.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, publish.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
    }

    [Fact]
    public async Task OtherUser_SomeoneElsesDraft_GetsNotFoundForEveryChange()
    {
        var draft = await CreateAsync(_factory.CreateClientFor(Cook), Draft("Secret"));
        var other = _factory.CreateClientFor(OtherCook);

        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync(other, draft.Id, Draft("Mine now") with { Version = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PublishAsync(other, draft.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync(new Uri(RecipePaths.Recipe(draft.Id), UriKind.Relative), Token)).StatusCode);
    }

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
    public async Task Save_PublishedRecipeWithoutSteps_Returns400()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay());
        await PublishAsync(cook, recipe.Id);

        var errors = await ErrorsAsync(await PutAsync(cook, recipe.Id, Satay(version: 2) with { Steps = [] }));

        Assert.Equal(["NeedsStep"], errors["steps"]);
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

    [Fact]
    public async Task Ingredients_CatalogueCarriesTheShortWords()
    {
        var cook = _factory.CreateClientFor(Cook);

        var catalogue = (await cook.GetFromJsonAsync(RecipePaths.Ingredients, RSipeJsonContext.Default.IngredientNameArray, Token))!;

        Assert.Equal("boter", catalogue.Single(ingredient => ingredient.NameNl == "roomboter").ShortNames);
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

    [Fact]
    public async Task Delete_OwnRecipe_RemovesIt()
    {
        var cook = _factory.CreateClientFor(Cook);
        var draft = await CreateAsync(cook, Satay());

        var delete = await cook.DeleteAsync(new Uri(RecipePaths.Recipe(draft.Id), UriKind.Relative), Token);
        var get = await cook.GetAsync(new Uri(RecipePaths.Recipe(draft.Id), UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }

    [Fact]
    public async Task Model_HasNoPendingChanges()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<RSipeDbContext>();

        Assert.False(database.Database.HasPendingModelChanges());
        Assert.Empty(await database.Database.GetPendingMigrationsAsync(Token));
    }
}
