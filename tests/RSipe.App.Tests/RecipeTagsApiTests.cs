using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.RecipeApiKit;

namespace RSipe.App.Tests;

/// <summary>The style and spice tags of a recipe over the API: saved, kept, cleared, refused and compared on a resend.</summary>
public sealed class RecipeTagsApiTests : IAsyncLifetime
{
    private const string Cook = "Test cook";

    private readonly AppFactory _factory = new();

    public async ValueTask InitializeAsync() => await _factory.MigrateDatabaseAsync(Token);

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Create_WithStyleAndSpice_GivesThemOnTheRecipeAndInTheList()
    {
        var cook = _factory.CreateClientFor(Cook);

        var created = await CreateAsync(cook, Satay() with { Style = RecipeStyle.Easy, Spice = RecipeSpice.Medium });

        Assert.Equal(RecipeStyle.Easy, created.Style);
        Assert.Equal(RecipeSpice.Medium, created.Spice);
        var listed = Assert.Single(await ListAsync(cook));
        Assert.Equal(RecipeStyle.Easy, listed.Style);
        Assert.Equal(RecipeSpice.Medium, listed.Spice);
    }

    [Theory]
    [InlineData(null, null, RecipeStyle.Fancy, RecipeSpice.Hot)]
    [InlineData(RecipeStyle.None, RecipeSpice.None, RecipeStyle.None, RecipeSpice.None)]
    [InlineData(RecipeStyle.Easy, RecipeSpice.Mild, RecipeStyle.Easy, RecipeSpice.Mild)]
    public async Task Save_WithOrWithoutTheTags_StoresThoseItNames_ElseKeepsTheStored(
        RecipeStyle? style, RecipeSpice? spice, RecipeStyle storedStyle, RecipeSpice storedSpice)
    {
        var cook = _factory.CreateClientFor(Cook);
        var created = await CreateAsync(cook, Satay() with { Style = RecipeStyle.Fancy, Spice = RecipeSpice.Hot });

        var response = await PutAsync(cook, created.Id, Satay(version: 1) with { Name = "Renamed", Style = style, Spice = spice });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
        Assert.Equal(storedStyle, saved.Style);
        Assert.Equal(storedSpice, saved.Spice);
    }

    [Theory]
    [InlineData(99, 1)]
    [InlineData(1, 99)]
    public async Task Save_AnUnknownTag_IsRefused(int style, int spice)
    {
        var cook = _factory.CreateClientFor(Cook);
        var created = await CreateAsync(cook, Satay());

        var response = await PutAsync(cook, created.Id, Satay(version: 1) with { Style = (RecipeStyle)style, Spice = (RecipeSpice)spice });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Save_SentAgainOnTheOldVersion_ComparesTheTags()
    {
        var cook = _factory.CreateClientFor(Cook);
        var created = await CreateAsync(cook, Satay());
        var landed = Satay(version: 1) with { Style = RecipeStyle.Easy, Spice = RecipeSpice.Mild };
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(cook, created.Id, landed)).StatusCode);

        var same = await PutAsync(cook, created.Id, landed);
        var changed = await PutAsync(cook, created.Id, landed with { Spice = RecipeSpice.Hot });

        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
    }
}
