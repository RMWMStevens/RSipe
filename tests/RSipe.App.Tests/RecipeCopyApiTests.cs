using System.Text.Json;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.RecipeApiKit;

namespace RSipe.App.Tests;

/// <summary>A copy of another member's recipe and its "Based on" line, as the server keeps it.</summary>
public sealed class RecipeCopyApiTests : IAsyncLifetime
{
    private const string Cook = "Test cook";
    private const string Copier = "Other cook";

    private readonly AppFactory _factory = new();
    private HttpClient _cook = null!;
    private HttpClient _copier = null!;
    private RecipeDetails _original = null!;

    public async ValueTask InitializeAsync()
    {
        await _factory.MigrateDatabaseAsync(Token);
        _cook = _factory.CreateClientFor(Cook);
        _copier = _factory.CreateClientFor(Copier);
        _original = await ShareKit.CreatePublishedAsync(_cook, ShareKit.Satay(language: "en"));
    }

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    private RecipeSave CopySave() => ShareKit.Satay(language: "en") with { BasedOn = _original.Id };

    private static async Task<RecipeDetails> GetAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipe(id), RSipeJsonContext.Default.RecipeDetails, Token))!;

    private static async Task<RecipeDetails> SavedAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, response.StatusCode.ToString());
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
    }

    private RecipeBasedOn Line(string name = "Chicken satay with rice") => new(_original.Id, name, Cook, "en");

    [Fact]
    public async Task Create_FromAnotherMembersRecipe_KeepsTheOriginalInEveryAnswer()
    {
        var copy = await CreateAsync(_copier, CopySave());

        Assert.Equal(Line(), copy.BasedOn);
        Assert.Equal(Line(), (await GetAsync(_copier, copy.Id)).BasedOn);
        var published = await SavedAsync(await PublishAsync(_copier, copy.Id));
        Assert.Equal(Line(), published.BasedOn);
        Assert.Equal(Line(), (await GetAsync(_cook, copy.Id)).BasedOn);
        Assert.Null((await GetAsync(_cook, _original.Id)).BasedOn);
    }

    [Theory]
    [InlineData(SourceKind.Website)]
    [InlineData(SourceKind.Product)]
    public async Task Create_OfACopy_KeepsTheSourceNameAndLinkNextToTheLine(SourceKind source)
    {
        var brand = source == SourceKind.Product ? "Satay Farm" : null;

        var copy = await CreateAsync(_copier, ShareKit.Satay(source: source) with { SourceBrand = brand, BasedOn = _original.Id });

        Assert.Equal((source, "Satay Corner", "https://example.com/satay"), (copy.SourceKind, copy.SourceName, copy.SourceLink));
        Assert.Equal(_original.Id, copy.BasedOn!.RecipeId);
    }

    [Fact]
    public async Task TheLine_ShowsTheNameTheOriginalHasNow()
    {
        var copy = await CreateAsync(_copier, CopySave());

        await SavedAsync(await PutAsync(_cook, _original.Id, ShareKit.Satay("Satay, my way", language: "en") with { Version = _original.Version }));

        Assert.Equal(Line("Satay, my way"), (await GetAsync(_copier, copy.Id)).BasedOn);
    }

    [Fact]
    public async Task DeleteOfTheOriginal_LeavesTheLineWithTheLastNameAndNoRecipe()
    {
        var copy = await CreateAsync(_copier, CopySave());
        await SavedAsync(await PutAsync(_cook, _original.Id, ShareKit.Satay("Satay, my way", language: "en") with { Version = _original.Version }));

        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(_cook, _original.Id)).StatusCode);

        Assert.Equal(new RecipeBasedOn(null, "Satay, my way", Cook, "en"), (await GetAsync(_copier, copy.Id)).BasedOn);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Save_WithAnotherOrNoOriginal_ChangesNothingAboutTheLine(bool another)
    {
        var other = await ShareKit.CreatePublishedAsync(_cook, ShareKit.Satay("Peanut noodles"));
        var copy = await CreateAsync(_copier, CopySave());

        var saved = await SavedAsync(await PutAsync(_copier, copy.Id, CopySave() with { BasedOn = another ? other.Id : null, Version = copy.Version }));

        Assert.Equal(Line(), saved.BasedOn);
        Assert.Equal(Line(), (await GetAsync(_copier, copy.Id)).BasedOn);
    }

    [Fact]
    public async Task Save_OfARecipeThatIsNoCopy_AddsNoLine()
    {
        var own = await CreateAsync(_copier, ShareKit.Satay("My own satay"));

        var saved = await SavedAsync(await PutAsync(_copier, own.Id, CopySave() with { Version = own.Version }));

        Assert.Null(saved.BasedOn);
    }

    [Theory]
    [InlineData("own")]
    [InlineData("draft of another member")]
    [InlineData("unknown")]
    public async Task Create_FromARecipeThatCannotBeCopied_SavesTheRecipeWithoutALine(string kind)
    {
        var id = kind switch
        {
            "own" => (await ShareKit.CreatePublishedAsync(_copier, ShareKit.Satay("My own satay"))).Id,
            "draft of another member" => (await ShareKit.CreateDraftAsync(_cook, ShareKit.Satay("Not yet"))).Id,
            _ => 9999,
        };

        var copy = await CreateAsync(_copier, CopySave() with { BasedOn = id });

        Assert.Null(copy.BasedOn);
        Assert.Null((await GetAsync(_copier, copy.Id)).BasedOn);
    }

    [Fact]
    public async Task Create_SentAgain_MakesNoSecondCopy()
    {
        var save = CopySave() with { CreateKey = Guid.NewGuid() };
        var first = await CreateAsync(_copier, save);

        var again = await _copier.PostAsJsonAsync(RecipePaths.Recipes, save, RSipeJsonContext.Default.RecipeSave, Token);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var recipe = await SavedAsync(again);
        Assert.Equal((first.Id, Line()), (recipe.Id, recipe.BasedOn));
        Assert.Single(await ListAsync(_copier), summary => summary.IsMine);
    }

    [Fact]
    public async Task ChangesToTheOriginal_ChangeNothingInTheCopyButTheNameInTheLine()
    {
        var original = await ShareKit.CreatePublishedAsync(_cook, VariationApiKit.Satay());
        var copy = await CreateAsync(_copier, VariationApiKit.Satay() with { BasedOn = original.Id });
        var before = await GetAsync(_copier, copy.Id);

        var changed = VariationApiKit.Satay(original.Version, VariationApiKit.Vegan()) with { Name = "Satay, my way", Description = "Better now." };
        await SavedAsync(await PutAsync(_cook, original.Id, changed));

        var after = await GetAsync(_copier, copy.Id);
        Assert.Equal("Satay, my way", after.BasedOn!.Name);
        Assert.Equal(Json(before with { BasedOn = null }), Json(after with { BasedOn = null }));
    }

    [Fact]
    public async Task DeleteOfTheCopy_Works_AndKeepsTheOriginal()
    {
        var copy = await CreateAsync(_copier, CopySave());

        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(_copier, copy.Id)).StatusCode);

        Assert.Equal(0, await _factory.WithDatabaseAsync(database => Task.FromResult(database.RecipeOrigins.Count())));
        Assert.Equal(_original.Name, (await GetAsync(_cook, _original.Id)).Name);
    }

    private static string Json(RecipeDetails recipe) => JsonSerializer.Serialize(recipe, RSipeJsonContext.Default.RecipeDetails);
}
