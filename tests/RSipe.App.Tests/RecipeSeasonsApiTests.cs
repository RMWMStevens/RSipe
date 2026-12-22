using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.RecipeApiKit;

namespace RSipe.App.Tests;

/// <summary>The seasons of a recipe over the API: saved, kept, cleared, refused and compared on a resend.</summary>
public sealed class RecipeSeasonsApiTests : IAsyncLifetime
{
    private const string Cook = "Test cook";

    private const RecipeSeasons SummerAndChristmas = RecipeSeasons.Summer | RecipeSeasons.Christmas;

    private readonly AppFactory _factory = new();

    public async ValueTask InitializeAsync() => await _factory.MigrateDatabaseAsync(Token);

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Create_WithSeasons_GivesThemOnTheRecipeAndInTheList()
    {
        var cook = _factory.CreateClientFor(Cook);

        var created = await CreateAsync(cook, Satay() with { Seasons = SummerAndChristmas });

        Assert.Equal(SummerAndChristmas, created.Seasons);
        Assert.Equal(SummerAndChristmas, Assert.Single(await ListAsync(cook)).Seasons);
    }

    [Theory]
    [InlineData(null, SummerAndChristmas)]
    [InlineData(RecipeSeasons.None, RecipeSeasons.None)]
    [InlineData(RecipeSeasons.Winter, RecipeSeasons.Winter)]
    public async Task Save_WithOrWithoutSeasons_StoresThoseItNames_ElseKeepsTheStored(RecipeSeasons? sent, RecipeSeasons stored)
    {
        var cook = _factory.CreateClientFor(Cook);
        var created = await CreateAsync(cook, Satay() with { Seasons = SummerAndChristmas });

        var response = await PutAsync(cook, created.Id, Satay(version: 1) with { Name = "Renamed", Seasons = sent });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
        Assert.Equal(stored, saved.Seasons);
    }

    [Fact]
    public async Task Save_AnUnknownSeason_IsRefused()
    {
        var cook = _factory.CreateClientFor(Cook);
        var created = await CreateAsync(cook, Satay());

        var response = await PutAsync(cook, created.Id, Satay(version: 1) with { Seasons = (RecipeSeasons)256 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(SummerAndChristmas, HttpStatusCode.OK)]
    [InlineData(null, HttpStatusCode.OK)]
    [InlineData(RecipeSeasons.Winter, HttpStatusCode.Conflict)]
    public async Task Save_SentAgainOnTheOldVersion_ComparesTheSeasons(RecipeSeasons? again, HttpStatusCode answer)
    {
        var cook = _factory.CreateClientFor(Cook);
        var created = await CreateAsync(cook, Satay());
        var landed = Satay(version: 1) with { Seasons = SummerAndChristmas };
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(cook, created.Id, landed)).StatusCode);

        var response = await PutAsync(cook, created.Id, landed with { Seasons = again });

        Assert.Equal(answer, response.StatusCode);
    }
}
