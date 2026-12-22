using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.RecipeApiKit;

namespace RSipe.App.Tests;

/// <summary>A create or a save that is sent again because its answer got lost.</summary>
public sealed class RecipeResendApiTests : IAsyncLifetime
{
    private const string Cook = "Test cook";

    private static readonly Guid Key = new("11111111-2222-3333-4444-555555555555");

    private readonly AppFactory _factory = new();

    public async ValueTask InitializeAsync() => await _factory.MigrateDatabaseAsync(Token);

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Create_SameKeyAgain_Answers200WithTheFirstRecipeAndMakesNoSecond()
    {
        var cook = _factory.CreateClientFor(Cook);
        var first = await CreateAsync(cook, Satay() with { CreateKey = Key });

        var again = await cook.PostAsJsonAsync(RecipePaths.Recipes, Satay() with { CreateKey = Key, Name = "Changed since" }, RSipeJsonContext.Default.RecipeSave, Token);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var recipe = (await again.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
        Assert.Equal((first.Id, first.Name, 1), (recipe.Id, recipe.Name, recipe.Version));
        Assert.Single(await ListAsync(cook));
    }

    [Fact]
    public async Task Create_SameKeyAtTheSameMoment_MakesOneRecipe()
    {
        var cook = _factory.CreateClientFor(Cook);

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ =>
            cook.PostAsJsonAsync(RecipePaths.Recipes, Satay() with { CreateKey = Key }, RSipeJsonContext.Default.RecipeSave, Token)));

        Assert.All(answers, answer => Assert.True(answer.IsSuccessStatusCode, answer.StatusCode.ToString()));
        Assert.Single(await ListAsync(cook));
    }

    [Fact]
    public async Task Create_AnotherMembersKey_MakesTheirOwnRecipe()
    {
        var cook = _factory.CreateClientFor(Cook);
        var first = await CreateAsync(cook, Satay() with { CreateKey = Key });

        var theirs = await CreateAsync(_factory.CreateClientFor("Other cook"), Satay() with { CreateKey = Key });

        Assert.NotEqual(first.Id, theirs.Id);
    }

    [Fact]
    public async Task Create_WithoutAKey_MakesARecipeEachTime()
    {
        var cook = _factory.CreateClientFor(Cook);

        await CreateAsync(cook, Satay());
        await CreateAsync(cook, Satay());

        Assert.Equal(2, (await ListAsync(cook)).Length);
    }

    [Fact]
    public async Task Save_ThatAlreadyLanded_Answers200AndKeepsTheVersion()
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay());
        // A whole amount, a name new to the catalogue and a variation: each is stored in another form than it is sent.
        var save = Satay(version: 1) with { Name = "  Satay for two  ", Description = "" };
        save = save with { Ingredients = [.. save.Ingredients, new RecipeIngredientSave(2m, Unit.Piece, null, "Kaffir lime leaf", "en", " ", null, false)] };
        save = save with { Steps = [.. save.Steps, new RecipeStep("Add the kaffir lime leaf.", 2, false)] };
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(cook, recipe.Id, save)).StatusCode);

        var again = await PutAsync(cook, recipe.Id, save);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var stored = (await again.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
        Assert.Equal((2, "Satay for two"), (stored.Version, stored.Name));
    }

    [Theory]
    [InlineData("Another name", null)]
    [InlineData(null, "A name new to the catalogue")]
    public async Task Save_OlderVersionWithOtherContent_Returns409(string? name, string? newIngredient)
    {
        var cook = _factory.CreateClientFor(Cook);
        var recipe = await CreateAsync(cook, Satay());
        var landed = Satay(version: 1) with { Name = "From the phone" };
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(cook, recipe.Id, landed)).StatusCode);
        var other = landed with { Name = name ?? landed.Name };
        if (newIngredient is not null)
        {
            other = other with { Ingredients = [.. other.Ingredients, new RecipeIngredientSave(1m, Unit.Piece, null, newIngredient, "en", null, null, false)] };
        }

        var stale = await PutAsync(cook, recipe.Id, other);

        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
    }
}
