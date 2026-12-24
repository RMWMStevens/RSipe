using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Security;
using RSipe.App.Tests.Support;
using RSipe.DAL;
using RSipe.Lib;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.RecipeApiKit;

namespace RSipe.App.Tests;

/// <summary>The recipe API: who may call it, reading and listing recipes, whose they are, and deleting. The other calls have their own classes.</summary>
public sealed class RecipeApiTests : IAsyncLifetime
{
    private const string Cook = "Test cook";
    private const string OtherCook = "Other cook";

    private readonly AppFactory _factory = new();

    public async ValueTask InitializeAsync() => await _factory.MigrateDatabaseAsync(Token);

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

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
        {
            request.Content = JsonContent.Create(Satay(), RSipeJsonContext.Default.RecipeSave);
        }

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
    public async Task Get_SendsTheCataloguesDaysFreshWithEachLine()
    {
        var client = _factory.CreateClientFor(Cook);
        var created = await CreateAsync(client, Satay());

        var recipe = (await client.GetFromJsonAsync(RecipePaths.Recipe(created.Id), RSipeJsonContext.Default.RecipeDetails, Token))!;

        // Chicken thigh and onion have a days-fresh value in the seed files; ketjap manis and salt have none.
        Assert.Equal(new int?[] { 1, null, 59, null }, recipe.Ingredients.Select(line => line.DaysFresh));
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
        Assert.Null(line.DaysFresh);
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
        Assert.Equal(new RecipeSummary(otherPublished.Id, "Banana bread", RecipeTypes.Baking, 40, OtherCook, false, false, ListedAt: list[0].ListedAt, Version: 2, SourceKind: SourceKind.Website), list[0]);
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
