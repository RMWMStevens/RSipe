using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Tests.Support;
using RSipe.App.Translations;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.ContributedVariationApiKit;

namespace RSipe.App.Tests;

/// <summary>
/// The best-rated order of the contributed variations (docs/features/contributed-variations.md), also in the
/// translated copies a reader gets. Ann writes the recipe, Bo and Cy contribute a variation each.
/// </summary>
public sealed class ContributedVariationOrderApiTests : IAsyncLifetime
{
    private const string AnnEmail = "ann@example.com";
    private const string BoEmail = "bo@example.com";
    private const string CyEmail = "cy@example.com";

    private readonly FakeTranslator _fake = new();
    private readonly AppFactory _app;
    private HttpClient _ann = null!;
    private HttpClient _bo = null!;
    private HttpClient _cy = null!;

    public ContributedVariationOrderApiTests() => _app = new AppFactory { LoginEnabled = true, Translator = _fake };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Ann", AnnEmail);
        await _app.AddMemberAsync("Bo", BoEmail);
        await _app.AddMemberAsync("Cy", CyEmail);
        _ann = _app.ClientWithSession(await _app.SignInAsync(AnnEmail));
        _bo = _app.ClientWithSession(await _app.SignInAsync(BoEmail));
        _cy = _app.ClientWithSession(await _app.SignInAsync(CyEmail));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task<HttpResponseMessage> RateAsync(HttpClient client, int recipeId, int wouldMakeAgain, int contributedVariationId) =>
        client.PutAsync(RecipePaths.Rating(recipeId), JsonContent.Create(
            new RecipeRatingSave(wouldMakeAgain, ContributedVariationId: contributedVariationId),
            RSipeJsonContext.Default.RecipeRatingSave), Token);

    [Fact]
    public async Task Get_TheTranslatedCopies_KeepTheBestRatedOrder()
    {
        var created = await _ann.PostAsync(RecipePaths.Recipes, JsonContent.Create(Satay() with { Language = "en" }, RSipeJsonContext.Default.RecipeSave), Token);
        var draft = (await created.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeDetails, Token))!;
        Assert.Equal(HttpStatusCode.OK, (await _ann.PostAsync(RecipePaths.Publish(draft.Id), content: null, Token)).StatusCode);
        var recipe = (await _ann.GetFromJsonAsync(RecipePaths.Recipe(draft.Id), RSipeJsonContext.Default.RecipeDetails, Token))!;
        var low = await AddedAsync(_bo, recipe.Id, Vegan(recipe.Version, "Low"));
        var high = await AddedAsync(_cy, recipe.Id, Vegan(recipe.Version, "High"));
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            Assert.True(await scope.ServiceProvider.GetRequiredService<TranslationOrchestrator>().SweepAsync(Token));
        }
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_bo, recipe.Id, 1, low.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(_cy, recipe.Id, 5, high.Id)).StatusCode);

        var read = (await _ann.GetFromJsonAsync(RecipePaths.Recipe(draft.Id), RSipeJsonContext.Default.RecipeDetails, Token))!;

        Assert.Equal([high.Id, low.Id], read.ContributedVariations.Select(variation => variation.Id));
        Assert.Equal([high.Id, low.Id], read.Translated!.Dutch!.ContributedVariations.Select(variation => variation.Id));
    }
}
